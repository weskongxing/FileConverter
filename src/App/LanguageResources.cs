using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;

namespace Fluent;

internal static class LanguageResources
{
    [ModuleInitializer]
    internal static void Initialize()
    {
        AssemblyLoadContext.Default.Resolving += (context,name)=>{
            if(name.Name!="Core.resources" || name.CultureName is not ("zh-CN" or "en"))return null;
            var path=Path.Combine(AppContext.BaseDirectory,"Languages",name.CultureName,"Core.resources.dll");
            return File.Exists(path)?context.LoadFromAssemblyPath(path):null;
        };
    }
}
