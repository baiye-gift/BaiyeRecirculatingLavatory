using System;
using System.Collections.Generic;
using Klei;
using KSerialization;
using TUNING;
using UnityEngine;

namespace BaiyeRecirculatingLavatory
{
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class Lavatory : KMonoBehaviour, IUsable, ISim200ms
    {
        private const float WaterPerStep = VisitRules.WaterPerStep;
        private const float Reserve = VisitRules.Reserve;
        private const float DirtyBuffer = 34f;
        private const float FilterPerKg = 0.2f;
        private const float Epsilon = 0.0001f;
        internal static readonly Tag Filter = new Tag("Filter");
        private static readonly Tag Water = GameTagExtensions.Create(SimHashes.Water);
        private static readonly Tag Dirty = GameTagExtensions.Create(SimHashes.DirtyWater);

        [MyCmpReq] private Storage storage = null;
        [MyCmpReq] private Operational operational = null;
        [MyCmpReq] private ToiletWorkableUse toilet = null;
        [MyCmpReq] private LavatoryWash wash = null;
        [MyCmpReq] private KSelectable selectable = null;
        [MyCmpReq] private KBatchedAnimController anim = null;

        [Serialize] private Ref<MinionIdentity> pendingWash = new Ref<MinionIdentity>();
        [Serialize] private float washTimeout;

        private ConduitFlow flow;
        private int inputCell;
        private int outputCell;
        private WorkChore<ToiletWorkableUse> urgent;
        private WorkChore<ToiletWorkableUse> scheduled;
        private WorkChore<LavatoryWash> washChore;
        private string currentClip;
        private int flushSubscription;
        private int flushAnimationSubscription;
        private readonly List<Chore> visitChores = new List<Chore>(2);
        private string statusText;
        private string statusDetails;
        private int displayedWaterLevel = -1;
        private GameObject privacyDoor;
        private KBatchedAnimController doorAnim;
        private bool doorRaised;
        private bool filtering;
        private bool drawing, draining, diverting;
        private int displayedSand = -1;
        private int displayedActivity = -1;
        private bool animatingWash;
        private bool flushPlaying;
        private bool usable;
        private static StatusItem status;

        private static readonly Chore.Precondition Available = new Chore.Precondition
        {
            id = "BaiyeLavatoryReady",
            description = "Lavatory requires clean water and space for waste",
            fn = (ref Chore.Precondition.Context context, object data) =>
                ((Lavatory)data).CanStartVisit() &&
                !context.consumerState.gameObject.HasTag(GameTags.Minions.Models.Bionic)
        };

        private static readonly Chore.Precondition ReservedWasher = new Chore.Precondition
        {
            id = "BaiyeLavatoryWashReservation",
            description = "Reserved for the Duplicant who just used this lavatory",
            fn = (ref Chore.Precondition.Context context, object data) =>
                ((Lavatory)data).CanStartWash(context.consumerState.gameObject)
        };

        protected override void OnSpawn()
        {
            base.OnSpawn();
            var building = GetComponent<Building>();
            inputCell = building.GetUtilityInputCell();
            outputCell = building.GetUtilityOutputCell();
            flow = Game.Instance.liquidConduitFlow;
            // BuildingConduitEndpoints already owns both ports. Reapply on load.
            LavatoryConfig.ConfigureControllers(GetComponent<ConduitConsumer>(), GetComponent<RequireInputs>(), toilet, wash);
            flow.AddConduitUpdater(TransferWater);
            toilet.SetOffsets(new[] { new CellOffset(0, 0) });
            wash.SetOffsets(new[] { building.GetRotatedOffset(new CellOffset(1, 0)) });
            flushSubscription = Subscribe((int)GameHashes.Flush, OnFlush);
            flushAnimationSubscription = Subscribe((int)GameHashes.AnimQueueComplete, OnFlushAnimationComplete);
            toilet.OnWorkableEventCB += VisitEvent;
            Components.Toilets.Add(this);
            Refresh(false);
        }

        protected override void OnCleanUp()
        {
            toilet.OnWorkableEventCB -= VisitEvent;
            if (privacyDoor != null)
            {
                privacyDoor.SetActive(false);
                Util.KDestroyGameObject(privacyDoor);
            }
            urgent?.Cancel("Lavatory removed");
            scheduled?.Cancel("Lavatory removed");
            washChore?.Cancel("Lavatory removed");
            Components.Toilets.Remove(this);
            Unsubscribe(ref flushSubscription);
            Unsubscribe(ref flushAnimationSubscription);
            if (flow != null)
                flow.RemoveConduitUpdater(TransferWater);
            operational.SetActive(false);
            base.OnCleanUp();
        }

        public bool IsUsable() => CanStartVisit();

        private float CleanMass => storage.GetMassAvailable(SimHashes.Water);
        private float DirtyMass => storage.GetMassAvailable(SimHashes.DirtyWater);

        private bool UserEnabled()
        {
            var enabled = GetComponent<BuildingEnabledButton>();
            return enabled == null || enabled.IsEnabled;
        }

        private bool CanStartVisit()
        {
            return GetVisitBlockReason() == VisitBlock.Ready;
        }

        // Keep chore availability and the player-facing status on the same checks.
        private VisitBlock GetVisitBlockReason() => VisitRules.Evaluate(
            UserEnabled(), toilet.worker != null || wash.worker != null, pendingWash.Get() != null,
            CleanMass + Epsilon >= Reserve,
            VisitRules.RoomForVisit(DirtyBuffer - DirtyMass, DUPLICANTSTATS.STANDARD.Secretions.PEE_PER_TOILET_PEE));
        private bool CanStartWash(GameObject candidate)
        {
            return UserEnabled() && candidate != null && pendingWash.Get()?.gameObject == candidate &&
                washTimeout > 0f && toilet.worker == null && CleanMass + Epsilon >= WaterPerStep;
        }

        public void Sim200ms(float dt)
        {
            UpdateWashReservation(dt);
            var actionable = CanStartVisit();
            if (actionable)
            {
                if (urgent == null || urgent.isComplete)
                    urgent = CreateVisitChore(true);
                if (scheduled == null || scheduled.isComplete)
                    scheduled = CreateVisitChore(false);
            }
            Refresh(actionable);
        }

        private WorkChore<ToiletWorkableUse> CreateVisitChore(bool emergency)
        {
            var types = Db.Get().ChoreTypes;
            var preconditions = ChorePreconditions.instance;
            var chore = new WorkChore<ToiletWorkableUse>(
                emergency ? types.Pee : types.BreakPee, toilet, allow_in_red_alert: false,
                ignore_schedule_block: true, only_when_operational: false, allow_prioritization: false,
                priority_class: PriorityScreen.PriorityClass.personalNeeds, add_to_daily_report: false);
            chore.AddPrecondition(emergency ? preconditions.IsBladderFull : preconditions.IsBladderNotFull);
            if (emergency)
                chore.AddPrecondition(preconditions.NotCurrentlyPeeing);
            chore.AddPrecondition(preconditions.IsPreferredAssignableOrUrgentBladder, GetComponent<Assignable>());
            chore.AddPrecondition(Available, this);
            visitChores.Add(chore);
            chore.AddPrecondition(preconditions.IsExclusivelyAvailableWithOtherChores, visitChores);
            chore.onExit += finished => visitChores.Remove(finished);
            return chore;
        }

        private void OnFlush(object data)
        {
            if (!(data is WorkerBase worker))
                return;

            storage.ConsumeAndGetDisease(Water, WaterPerStep, out float used, out var germs, out float temperature);
            float waste = toilet.lastAmountOfWasteMassRemovedFromDupe;
            float total = used + waste;
            if (total > 0f)
            {
                float mixed = (used * temperature + waste * DUPLICANTSTATS.STANDARD.Temperature.Internal.IDEAL) / total;
                byte disease = Db.Get().Diseases.GetIndex(DUPLICANTSTATS.STANDARD.Secretions.PEE_DISEASE);
                int added = DUPLICANTSTATS.STANDARD.Secretions.DISEASE_PER_PEE;
                var wasteGerms = SimUtil.CalculateFinalDiseaseInfo(germs, new SimUtil.DiseaseInfo { idx = disease, count = added });
                storage.AddLiquid(SimHashes.DirtyWater, total, mixed, wasteGerms.idx, wasteGerms.count);
                worker.GetComponent<PrimaryElement>()?.AddDisease(disease, added / 20, "RecirculatingLavatory.Flush");
            }

            var duplicant = worker.GetComponent<MinionIdentity>();
            if (duplicant != null)
            {
                pendingWash.Set(duplicant);
                washTimeout = 24f;
            }
            flushPlaying = true;
            anim.Play("flush", KAnim.PlayMode.Once);
            currentClip = "flush";
            UpdateEffects(true);
        }

        private void OnFlushAnimationComplete(object data)
        {
            if (!flushPlaying)
                return;
            flushPlaying = false;
            currentClip = null;
            Refresh(CanStartVisit());
        }

        private void UpdateWashReservation(float dt)
        {
            if (pendingWash.Get() == null)
            {
                if (washTimeout > 0f)
                    ClearWash();
                return;
            }
            if (wash.worker != null)
                return;
            washTimeout -= dt;
            if (washTimeout <= 0f)
            {
                ClearWash();
                return;
            }
            if (toilet.worker == null && (washChore == null || washChore.isComplete))
            {
                washChore = new WorkChore<LavatoryWash>(
                    Db.Get().ChoreTypes.WashHands, wash, run_until_complete: true, allow_in_red_alert: false,
                    ignore_schedule_block: true, only_when_operational: false, allow_prioritization: false,
                    priority_class: PriorityScreen.PriorityClass.personalNeeds, priority_class_value: 7,
                    ignore_building_assignment: true);
                washChore.AddPrecondition(ReservedWasher, this);
            }
        }

        internal void SetWashing(bool active) => animatingWash = active;

        internal void CompleteWash(WorkerBase worker)
        {
            storage.ConsumeAndGetDisease(Water, WaterPerStep, out float used, out var germs, out float temperature);
            if (used > 0f)
            {
                var body = worker.GetComponent<PrimaryElement>();
                if (body != null && body.DiseaseCount > 0)
                {
                    int maximum = DUPLICANTSTATS.STANDARD.Secretions.DISEASE_PER_PEE + 20000;
                    int removed = Math.Min(body.DiseaseCount, (int)(maximum * (used / WaterPerStep)));
                    germs = SimUtil.CalculateFinalDiseaseInfo(germs, new SimUtil.DiseaseInfo { idx = body.DiseaseIdx, count = removed });
                    body.ModifyDiseaseCount(-removed, "RecirculatingLavatory.Wash");
                }
                storage.AddLiquid(SimHashes.DirtyWater, used, temperature, germs.idx, germs.count);
            }
            pendingWash.Set(null);
            washTimeout = 0f;
            animatingWash = false;
        }

        private void ClearWash()
        {
            pendingWash.Set(null);
            washTimeout = 0f;
            washChore?.Cancel("Wash reservation expired");
            washChore = null;
        }

        // Match the game's LiquidPipeNetworkNoSink diagnostic. A dangling segment
        // can hold a full packet indefinitely, but cannot deliver it anywhere.
        private Outlet GetOutlet()
        {
            if (!flow.HasConduit(outputCell)) return Outlet.Missing;
            var network = Game.Instance.liquidConduitSystem.GetNetworkForCell(outputCell) as FlowUtilityNetwork;
            return VisitRules.Classify(true, network?.HasSinks);
        }

        private void TransferWater(float dt)
        {
            drawing = draining = diverting = false;
            if (!UserEnabled())
            {
                filtering = false;
                operational.SetActive(false);
                return;
            }
            float requested = operational.IsOperational
                ? Math.Min(VisitRules.FilterKgPerSecond * dt, Math.Min(DirtyMass, storage.GetMassAvailable(Filter) / FilterPerKg))
                : 0f;
            var outlet = GetOutlet();
            if (outlet == Outlet.Routed) ReleaseOverflow(10f * dt, requested);
            filtering = FilterWaste(requested);
            operational.SetActive(filtering);
            if (!filtering)
                DrawMakeUpWater(10f * dt);
        }

        private void DrawMakeUpWater(float limit)
        {
            if (!flow.HasConduit(inputCell))
                return;
            var contents = flow.GetContents(inputCell);
            if (contents.element != SimHashes.Water)
                return;
            float take = VisitRules.MakeUp(CleanMass, contents.mass, limit);
            if (take <= Epsilon)
                return;
            var accepted = flow.RemoveElement(inputCell, take);
            drawing = accepted.mass > 0f;
            if (drawing)
                storage.AddLiquid(accepted.element, accepted.mass, accepted.temperature, accepted.diseaseIdx, accepted.diseaseCount);
        }

        private void ReleaseOverflow(float limit, float requested)
        {
            float surplus = VisitRules.Overflow(CleanMass, requested);
            if (surplus <= Epsilon)
                return;
            var source = storage.FindPrimaryElement(SimHashes.Water);
            if (source == null || source.Mass <= Epsilon)
                return;
            float send = Math.Min(limit, Math.Min(surplus, source.Mass));
            int germs = (int)Math.Floor(source.DiseaseCount * (send / source.Mass));
            float accepted = flow.AddElement(outputCell, SimHashes.Water, send, source.Temperature, source.DiseaseIdx, germs);
            draining = accepted > 0f;
            if (draining)
                storage.ConsumeAndGetDisease(Water, accepted, out _, out _, out _);
        }

        private bool FilterWaste(float batch)
        {
            if (batch <= Epsilon)
                return false;

            storage.ConsumeAndGetDisease(Dirty, batch, out float processed, out var germs, out float temperature);
            if (processed <= 0f)
                return false;
            storage.ConsumeAndGetDisease(Filter, processed * FilterPerKg, out _, out var sandGerms, out _);
            VisitRules.Split(CleanMass, processed, out float recovered, out float dirt);
            diverting = processed - recovered > Epsilon;
            // Preserve the original germ split for recovered water. All other germs follow the dirt.
            int waterGerms = (int)Math.Ceiling(germs.count * 0.75d * ((double)recovered / processed));
            int dirtGerms = germs.count - waterGerms;
            if (recovered > 0f)
                storage.AddLiquid(SimHashes.Water, recovered, temperature, germs.idx, waterGerms);
            var dirtDisease = SimUtil.CalculateFinalDiseaseInfo(sandGerms, new SimUtil.DiseaseInfo { idx = germs.idx, count = dirtGerms });
            storage.AddOre(SimHashes.ToxicSand, dirt, temperature, dirtDisease.idx, dirtDisease.count);
            return true;
        }

        private void VisitEvent(Workable source, Workable.WorkableEvent ev)
        {
            if (ev == Workable.WorkableEvent.WorkStarted) ShowDoor(true);
            if (ev == Workable.WorkableEvent.WorkStopped) ShowDoor(false);
        }

        private void ShowDoor(bool occupied)
        {
            if (doorRaised == occupied) return;
            doorRaised = occupied;
            // Reverse from the visible segment if the chore ends or restarts mid-stroke.
            float start = 0f;
            if (privacyDoor != null)
            {
                float progress = doorAnim.GetPositionPercent();
                if (!float.IsNaN(progress)) start = 1f - Mathf.Clamp01(progress);
            }
            if (privacyDoor == null)
            {
                privacyDoor = new GameObject("LavatoryPrivacyDoor");
                privacyDoor.SetActive(false);
                privacyDoor.transform.SetParent(transform, false);
                doorAnim = privacyDoor.AddComponent<KBatchedAnimController>();
                doorAnim.AnimFiles = anim.AnimFiles;
                doorAnim.animScale = anim.animScale;
                doorAnim.animWidth = anim.animWidth;
                doorAnim.animHeight = anim.animHeight;
                doorAnim.sceneLayer = Grid.SceneLayer.Front;
                doorAnim.initialAnim = "raising";
                doorAnim.initialMode = KAnim.PlayMode.Paused;
            }

            var at = anim.PositionIncludingOffset;
            at.z = Grid.GetLayerZ(Grid.SceneLayer.Front);
            privacyDoor.transform.SetPosition(at);
            privacyDoor.SetActive(true);
            doorAnim.FlipX = anim.FlipX;
            doorAnim.Play(occupied ? "raising" : "lowering", KAnim.PlayMode.Once);
            if (start > 0f) doorAnim.SetPositionPercent(start);
            doorAnim.SetDirty();
        }

        private void Refresh(bool actionable)
        {
            ShowDoor(toilet.worker != null);
            UpdateWaterSymbols();
            if (usable != actionable)
            {
                usable = actionable;
                var prefab = GetComponent<KPrefabID>();
                if (usable)
                    prefab.AddTag(GameTags.Usable);
                else
                    prefab.RemoveTag(GameTags.Usable);
            }

            string clip = flushPlaying ? "flush" :
                (animatingWash || filtering || drawing || draining) ? "active" :
                toilet.worker != null ? "using" : "off";
            bool changed = clip != currentClip;
            if (changed)
            {
                currentClip = clip;
                anim.Play(clip, clip == "flush" ? KAnim.PlayMode.Once : KAnim.PlayMode.Loop);
            }

            UpdateEffects(changed);
            string nextStatus = BuildStatus();
            string nextDetails = BuildStatusDetails();
            if (nextStatus == statusText && nextDetails == statusDetails)
                return;
            statusText = nextStatus;
            statusDetails = nextDetails;
            if (status == null)
            {
                status = new StatusItem("BaiyeLavatoryState", "{STATE}", "{DETAIL}", "", StatusItem.IconType.Info,
                    NotificationType.Neutral, false, OverlayModes.None.ID);
                status.resolveStringCallback = (label, context) => label
                    .Replace("{STATE}", ((Lavatory)context).statusText)
                    .Replace("{DETAIL}", ((Lavatory)context).statusDetails);
            }
            selectable.ToggleStatusItem(status, true, this);
        }

        private void UpdateEffects(bool changed)
        {
            int sand = InteractionVisual.Sand(storage.GetMassAvailable(Filter));
            if (changed || sand != displayedSand)
            {
                for (int i = 0; i <= 5; i++)
                    anim.SetSymbolVisiblity("sand" + i, i == sand);
                displayedSand = sand;
            }
            int activity = InteractionVisual.Mask(drawing, draining, filtering, animatingWash);
            if (!changed && activity == displayedActivity) return;
            displayedActivity = activity;
            anim.SetSymbolVisiblity("intake", drawing);
            anim.SetSymbolVisiblity("exhaust", draining);
            anim.SetSymbolVisiblity("filtration", filtering);
            anim.SetSymbolVisiblity("rotor", filtering);
            anim.SetSymbolVisiblity("recycle", filtering);
            anim.SetSymbolVisiblity("washjet", animatingWash);
            anim.SetSymbolVisiblity("step", animatingWash);
        }

        private void UpdateWaterSymbols()
        {
            int level = WaterLevelVisual.ForMass(CleanMass);
            if (level == displayedWaterLevel)
                return;
            for (int amount = 0; amount <= WaterLevelVisual.MaximumKilograms; amount++)
                anim.SetSymbolVisiblity($"water_{amount:00}", WaterLevelVisual.Visible(level, amount));
            anim.SetSymbolVisiblity("reserve_mark_10", true);
            displayedWaterLevel = level;
        }

        private string BuildStatus()
        {
            var reason = GetVisitBlockReason();
            if (reason == VisitBlock.Disabled) return Text.Local("已禁用", "Disabled");
            if (reason == VisitBlock.Reserved)
                return Text.Local($"等待洗手 · {Math.Ceiling(washTimeout)} 秒", $"Waiting for handwashing · {Math.Ceiling(washTimeout)} s");
            if (reason == VisitBlock.Busy)
                return Text.Local(wash.worker != null ? "正在洗手" : "正在使用", wash.worker != null ? "Washing hands" : "In use");
            if (reason == VisitBlock.CleanWater) return Text.Local("净水不足", "Insufficient clean water");
            if (reason == VisitBlock.WasteCapacity)
            {
                return Text.Local("污水仓空间不足，等待过滤", "Insufficient waste space. Awaiting filtration");
            }
            return Text.Local("可以如厕", "Ready to use");
        }

        private string BuildStatusDetails()
        {
            var lines = new List<string>(6)
            {
                Text.Local($"净水合计 {BaiyeUnits.Mass(CleanMass)} / 24 kg\n浮球箱 {BaiyeUnits.Mass(Mathf.Min(CleanMass, Reserve))} / 10 kg · 顶箱 {BaiyeUnits.Mass(Mathf.Max(0, CleanMass - Reserve))} / 14 kg",
                    $"Clean water {BaiyeUnits.Mass(CleanMass)} / 24 kg\nFloat tank {BaiyeUnits.Mass(Mathf.Min(CleanMass, Reserve))} / 10 kg · Upper tank {BaiyeUnits.Mass(Mathf.Max(0, CleanMass - Reserve))} / 14 kg")
            };
            float dirtyRoom = Mathf.Max(0f, DirtyBuffer - DirtyMass);
            float need = Reserve + DUPLICANTSTATS.STANDARD.Secretions.PEE_PER_TOILET_PEE;
            lines.Add(Text.Local($"污水仓可用 {BaiyeUnits.Mass(dirtyRoom)}，每次需 {BaiyeUnits.Mass(need)}", $"Waste space {BaiyeUnits.Mass(dirtyRoom)}, {BaiyeUnits.Mass(need)} required per visit"));
            if (DirtyMass > Epsilon && storage.GetMassAvailable(Filter) <= Epsilon)
                lines.Add(Text.Local("底部滤芯需要滤料", "Bottom filter cartridge needs medium"));
            else if (DirtyMass > Epsilon && !operational.IsOperational)
                lines.Add(Text.Local("过滤需要供电", "Filtration requires power"));
            else if (filtering)
                lines.Add(Text.Local("正在过滤并回用", "Filtering and recycling"));
            var outlet = GetOutlet();
            if (outlet == Outlet.NoSink)
                lines.Add(Text.Local("出水管无接收端，余水转为污染土", "No receiving input. Overflow becomes polluted dirt"));
            else if (outlet == Outlet.Rebuilding)
                lines.Add(Text.Local("正在检查出水管网", "Checking outlet network"));
            else lines.Add(outlet == Outlet.Routed ? Text.Local("余水出口已接管", "Overflow pipe connected") :
                Text.Local("未接排水管：满箱后的余水随污染土排出", "No outlet pipe: excess water becomes polluted dirt"));
            if (outlet == Outlet.Routed && diverting)
                lines.Add(draining ? Text.Local("部分余水已排出，其余转为污染土", "Partial drainage. Remaining excess becomes polluted dirt")
                    : Text.Local("出水管未接收余水，已转为污染土", "Outlet backed up. Excess becomes polluted dirt"));
            lines.Add(Text.Local("回用水仍可能带菌", "Recycled water may still carry germs"));
            lines.Add(Text.Local("接口：左下净水进水 · 右中可选出水口 · 右下电力",
                "Ports: clean water inlet lower left · excess water outlet middle right · power lower right"));
            return string.Join("\n", lines);
        }
    }
}
