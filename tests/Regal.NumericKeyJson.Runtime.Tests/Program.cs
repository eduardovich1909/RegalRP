using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.Loader;
using System.IO;
using System.Globalization;
using System.Text.Json;
using System.Linq;

public static class Program
{
    public static void Main(string[] args)
    {
        if(Environment.Version.Major!=3||Environment.Version.Minor!=1||args.Length!=1)throw new Exception("Use actual production .NET Core 3.1 and compiled NeptuneEvo.dll.");
        string path=Path.GetFullPath(args[0]);AssemblyLoadContext.Default.Resolving+=(ctx,name)=>{
            string dep=Path.Combine(Path.GetDirectoryName(path),name.Name+".dll");
            return File.Exists(dep)?ctx.LoadFromAssemblyPath(dep):null;
        };
        var asm=AssemblyLoadContext.Default.LoadFromAssemblyPath(path);
        var slots=asm.GetType("NeptuneEvo.Database.AdminClearVehicleStore",true);
        var serialize=slots.GetMethod("SerializeSlots",BindingFlags.Public|BindingFlags.Static);
        var parse=slots.GetMethod("ParseSlots",BindingFlags.Public|BindingFlags.Static);
        bool oldFailed=false;try{JsonSerializer.Serialize(new Dictionary<int,int>());}catch(NotSupportedException){oldFailed=true;}
        if(!oldFailed)throw new Exception("Original empty garage serialization did not reproduce failure.");
        Console.WriteLine("PASS: actual 3.1 reproduces original empty numeric-key dictionary failure");
        CultureInfo.CurrentCulture=new CultureInfo("ar-SA");
        foreach(var value in new[]{new Dictionary<int,int>(),new Dictionary<int,int>{{0,100},{12,200}}})
        {
            string json=(string)serialize.Invoke(null,new object[]{value});
            var result=(Dictionary<int,int>)parse.Invoke(null,new object[]{json});
            if(result==null||result.Count!=value.Count||!value.All(x=>result.TryGetValue(x.Key,out int v)&&v==x.Value))throw new Exception("Slot round trip failed.");
            if(value.Count==0?json!="{}":json!="{\"0\":100,\"12\":200}")throw new Exception("Slot shape changed.");
        }
        Console.WriteLine("PASS: actual compiled production slot serializer empty and populated canonical round trips");
        foreach(string raw in new[]{"{\"01\":1}","{\"1\":2,\"1\":3}","{\"1\":0}","[]"})
            if(parse.Invoke(null,new object[]{raw})!=null)throw new Exception("Malformed slot JSON accepted.");
        Console.WriteLine("PASS: malformed, duplicate and alias keys rejected");
        var org=asm.GetType("NeptuneEvo.Database.OrgVehicleGovSaleStore",true);
        string ranks=(string)org.GetMethod("DefaultRanksJson").Invoke(null,null);
        using(var doc=JsonDocument.Parse(ranks))if(!doc.RootElement.TryGetProperty("2",out var owner)||owner.GetProperty("Access").GetArrayLength()==0)throw new Exception("Default roles failed.");
        var furniture=asm.GetType("NeptuneEvo.Database.FurnitureCraftStore",true);
        string recipe=(string)furniture.GetMethod("RecipeJson").Invoke(null,new object[]{new Dictionary<short,int>{{238,3}}});
        if(recipe!="{\"238\":3}")throw new Exception("Recipe shape changed.");
        Console.WriteLine("PASS: actual compiled default roles and numeric recipe via production runtime");
    }
}
