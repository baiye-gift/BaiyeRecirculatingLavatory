using TUNING;
using SEARCH_TERMS = STRINGS.SEARCH_TERMS;
using UnityEngine;

namespace BaiyeRecirculatingLavatory
{
    public sealed class LavatoryConfig : IBuildingConfig
    {
        public const string Id = "BaiyeRecirculatingLavatory";
        public const string Anim = "baiye_recirculating_lavatory_kanim";

        public override BuildingDef CreateBuildingDef()
        {
            var def = BuildingTemplates.CreateBuildingDef(
                Id, 2, 3, Anim, 60, 45f,
                new[] { 350f, 100f }, new[] { MATERIALS.METAL, MATERIALS.ALL_GLASSES },
                800f, BuildLocationRule.OnFloor, BUILDINGS.DECOR.NONE, NOISE_POLLUTION.NOISY.TIER1);
            def.InputConduitType = ConduitType.Liquid;
            def.OutputConduitType = ConduitType.Liquid;
            def.UtilityInputOffset = new CellOffset(0, 0);
            def.UtilityOutputOffset = new CellOffset(1, 1);
            def.RequiresPowerInput = true;
            def.PowerInputOffset = new CellOffset(1, 0);
            def.EnergyConsumptionWhenActive = VisitRules.FilterWatts;
            def.SelfHeatKilowattsWhenActive = 1f;
            def.Overheatable = false;
            def.PermittedRotations = PermittedRotations.FlipH;
            def.ViewMode = OverlayModes.LiquidConduits.ID;
            def.DefaultAnimState = "off";
            def.AudioCategory = "Metal";
            def.AddSearchTerms(SEARCH_TERMS.TOILET);
            return def;
        }

        public override void ConfigureBuildingTemplate(GameObject go, Tag prefabTag)
        {
            var prefab = go.GetComponent<KPrefabID>();
            prefab.AddTag(RoomConstraints.ConstraintTags.ToiletType);
            prefab.AddTag(RoomConstraints.ConstraintTags.FlushToiletType);
            prefab.AddTag(RoomConstraints.ConstraintTags.WashStation);
            prefab.AddTag(RoomConstraints.ConstraintTags.AdvancedWashStation);

            var storage = BuildingTemplates.CreateDefaultStorage(go);
            storage.capacityKg = 92f;
            storage.showInUI = true;
            storage.doDiseaseTransfer = false;
            storage.SetDefaultStoredItemModifiers(Storage.StandardSealedStorage);

            var delivery = go.AddOrGet<ManualDeliveryKG>();
            delivery.SetStorage(storage);
            delivery.RequestedItemTag = Lavatory.Filter;
            delivery.capacity = 24f;
            delivery.refillMass = 8f;
            delivery.choreTypeIDHash = Db.Get().ChoreTypes.FetchCritical.IdHash;

            var dropper = go.AddOrGet<ElementDropper>();
            dropper.emitMass = 2f;
            dropper.emitTag = GameTagExtensions.Create(SimHashes.ToxicSand);
            dropper.emitOffset = new Vector3(1f, 0.6f, 0f);

            var toiletUse = go.AddOrGet<ToiletWorkableUse>();
            toiletUse.workLayer = Grid.SceneLayer.BuildingFront;
            var ownable = go.AddOrGet<Ownable>();
            ownable.slotID = Db.Get().AssignableSlots.Toilet.Id;
            ownable.canBePublic = true;
            go.AddOrGet<LoopingSounds>();
            Prioritizable.AddRef(go);
            go.AddOrGetDef<RocketUsageRestriction.Def>();
            prefab.prefabInitFn += instance =>
            {
                var workable = instance.GetComponent<ToiletWorkableUse>();
                workable.workerTypeOverrideAnims.Add(MinionConfig.ID, new[] { Assets.GetAnim("anim_interacts_toiletflush_kanim") });
                workable.workerTypePstAnims.Add(MinionConfig.ID, new HashedString[] { "working_pst" });
            };
        }

        internal static void ConfigureControllers(ConduitConsumer consumer, RequireInputs inputs,
            ToiletWorkableUse toilet, LavatoryWash wash)
        {
            // BuildingLoader adds an unbounded consumer. Only DrawMakeUpWater may pull.
            if (!object.ReferenceEquals(consumer, null))
            {
                consumer.SetOnState(false);
                consumer.isConsuming = false;
                consumer.consumptionRate = 0f;
                consumer.forceAlwaysSatisfied = true;
                consumer.IsSatisfied = true;
            }
            if (!object.ReferenceEquals(inputs, null))
            {
                inputs.SetRequirements(true, false);
                inputs.requireConduitHasMass = false;
                inputs.visualizeRequirements = RequireInputs.Requirements.AllPower;
            }
            // StandardWorker plays working_pre/loop/pst on the duplicant.
            // The building has separate using, flush and washing clips.
            toilet.synchronizeAnims = false;
            wash.synchronizeAnims = false;
        }

        public override void DoPostConfigureComplete(GameObject go)
        {
            ConfigureControllers(go.GetComponent<ConduitConsumer>(), go.GetComponent<RequireInputs>(),
                go.GetComponent<ToiletWorkableUse>(), go.AddOrGet<LavatoryWash>());
            // This storage-backed outlet is optional until the tank is full.
            // Keep the registered conduit endpoint, not the vanilla global interlock.
            var outputs = go.GetComponent<RequireOutputs>();
            if (outputs != null) UnityEngine.Object.DestroyImmediate(outputs);
            go.AddOrGet<Lavatory>();
        }
    }
}
