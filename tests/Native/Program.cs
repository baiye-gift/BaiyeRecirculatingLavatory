using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using BaiyeRecirculatingLavatory;
class Program {
    static void Main() {
        AppDomain.CurrentDomain.AssemblyResolve += (_, e) => {
            var path = Path.Combine(@"D:\steam\steamapps\common\OxygenNotIncluded\OxygenNotIncluded_Data\Managed", new AssemblyName(e.Name).Name+".dll");
            return File.Exists(path) ? Assembly.LoadFrom(path) : null;
        };
        Run();
    }
    static T Blank<T>() => (T)RuntimeHelpers.GetUninitializedObject(typeof(T));
    static void Run() {
        var c=Blank<ConduitConsumer>();
        var i=Blank<RequireInputs>();
        var t=Blank<ToiletWorkableUse>();
        var w=Blank<LavatoryWash>();
        var configure=typeof(LavatoryConfig).GetMethod("ConfigureControllers",BindingFlags.NonPublic|BindingFlags.Static);
        var tick=typeof(ConduitConsumer).GetMethod("ConduitUpdate",BindingFlags.NonPublic|BindingFlags.Instance);
        for(int pass=0; pass<2; pass++){
            c.SetOnState(true);
            c.isConsuming=true;
            c.consumptionRate=float.PositiveInfinity;
            t.synchronizeAnims=w.synchronizeAnims=true;
            i.requireConduitHasMass=true;
            configure.Invoke(null,new object[]{c,i,t,w});
            if(c.isOn||c.isConsuming||c.consumptionRate!=0||!c.IsSatisfied||i.requireConduitHasMass) throw new Exception("input");
            if(t.synchronizeAnims||w.synchronizeAnims) throw new Exception("animation");
            for(int n=0;n<500;n++) tick.Invoke(c,new object[]{0.2f});
        }
        Console.WriteLine("PASS two controller initializations, 1000 native consumer callbacks, independent worker animations configured");
    }
}
