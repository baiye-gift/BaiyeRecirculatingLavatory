using System;
using HarmonyLib;

namespace BaiyeRecirculatingLavatory
{
    public sealed class LavatoryMod : KMod.UserMod2 { }

    // ToiletWorkableUse has a private constructor and inherits this virtual method.
    // StandardWorker applies the offset for the duration of work and undoes it on exit.
    [HarmonyPatch(typeof(Workable), nameof(Workable.GetWorkOffset))]
    internal static class SeatAlignment
    {
        private static void Postfix(Workable __instance, ref UnityEngine.Vector3 __result)
        {
            if (!(__instance is ToiletWorkableUse) || __instance.GetComponent<Lavatory>() == null)
                return;
            int direction = __instance.GetComponent<Building>().GetRotatedOffset(new CellOffset(1, 0)).x;
            __result += new UnityEngine.Vector3(direction * InteractionVisual.SeatX, InteractionVisual.SeatY, 0f);
        }
    }

    internal static class Text
    {
        internal static string Local(string zh, string en)
        {
            return Localization.GetLocale()?.Code?.StartsWith("zh", StringComparison.OrdinalIgnoreCase) == true ? zh : en;
        }
    }

    [HarmonyPatch(typeof(Localization), nameof(Localization.Initialize))]
    internal static class LavatoryStrings
    {
        private static void Postfix()
        {
            const string key = "STRINGS.BUILDINGS.PREFABS.BAIYERECIRCULATINGLAVATORY";
            Strings.Add(key + ".NAME", Text.Local("循环冲水马桶", "Recirculating Lavatory"));
            Strings.Add(key + ".DESC", Text.Local(
                "配有可视水箱、洗手盆与内置滤砂芯的卫浴设备。",
                "A lavatory with a visible water tank, handwash basin, and built-in sand filter."));
            Strings.Add(key + ".EFFECT", Text.Local(
                "用水冲洗和洗手，消耗滤料并用电将污水处理回用。满 24 kg 后，优先排水，排不出的余水转为污染土。回用水可能带菌。",
                "Flushes and washes hands using water. Uses filtration medium and electricity to recycle polluted water. Above 24 kg, excess water goes to the pipe first. Any remainder becomes polluted dirt. Recycled water may carry germs."));
        }
    }

    [HarmonyPatch(typeof(Db), nameof(Db.Initialize))]
    internal static class LavatoryRegistration
    {
        private static void Postfix(Db __instance)
        {
            ModUtil.AddBuildingToPlanScreen((HashedString)"Plumbing", LavatoryConfig.Id);
            var tech = __instance.Techs.Get("SanitationSciences");
            if (tech != null && !tech.unlockedItemIDs.Contains(LavatoryConfig.Id))
                tech.unlockedItemIDs.Add(LavatoryConfig.Id);
            Debug.Log("[BaiyeRecirculatingLavatory] Plumbing registration complete.");
        }
    }
}

