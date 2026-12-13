using UnityEngine;

namespace BaiyeRecirculatingLavatory
{
    public sealed class LavatoryWash : Workable
    {
        [MyCmpReq] private Lavatory lavatory = null;

        protected override void OnPrefabInit()
        {
            base.OnPrefabInit();
            workLayer = Grid.SceneLayer.BuildingFront;
            showProgressBar = true;
            resetProgressOnStop = true;
            shouldTransferDiseaseWithWorker = false;
            SetReportType(ReportManager.ReportType.PersonalTime);
            SetWorkTime(5f);
        }

        public override Vector3 GetWorkOffset()
        {
            int direction = GetComponent<Building>().GetRotatedOffset(new CellOffset(1, 0)).x;
            return new Vector3(direction * InteractionVisual.WashX, InteractionVisual.WashY, 0f);
        }

        public override AnimInfo GetAnim(WorkerBase worker)
        {
            overrideAnims = new[] { Assets.GetAnim("anim_interacts_washbasin_kanim") };
            return base.GetAnim(worker);
        }

        protected override void OnStartWork(WorkerBase worker)
        {
            base.OnStartWork(worker);
            lavatory.SetWashing(true);
        }

        protected override void OnCompleteWork(WorkerBase worker)
        {
            lavatory.CompleteWash(worker);
            base.OnCompleteWork(worker);
        }

        protected override void OnStopWork(WorkerBase worker)
        {
            lavatory.SetWashing(false);
            base.OnStopWork(worker);
        }
    }
}
