using System;
using System.IO;
using System.Threading.Tasks;
using Windows.Management.Deployment;
using FileConverter.Services;
namespace Fluent;
internal static class Identity
{
    public static bool? Registered()
    {
        try{
            var packages=new PackageManager().FindPackagesForUser("", "weskongxing.FileConverter", "CN=weskongxing.FileConverter");
            foreach(var package in packages)
                if(package.Status.VerifyIsOK() && Path.TrimEndingDirectorySeparator(package.EffectiveExternalLocation.Path)
                    .Equals(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory),StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }catch(Exception ex){
            FileConverter.Diagnostics.Debug.Log(ex.Message);
            return null;
        }
    }

    public static async Task Register()
    {
        if(!OperatingSystem.IsWindowsVersionAtLeast(10,0,22000))return;
        var manager=new PackageManager();
        var developerManifest=Path.Combine(AppContext.BaseDirectory,"DeveloperIdentity","AppxManifest.xml");
        if (File.Exists(developerManifest))
        {
            // Local test packages on developer-enabled Windows only. Never enable developer mode here.
            var registration=new RegisterPackageOptions { ExternalLocationUri=new Uri(AppContext.BaseDirectory), DeveloperMode=true };
            var dev=await manager.RegisterPackageByUriAsync(new Uri(developerManifest),registration);
            if(dev.ExtendedErrorCode!=null)throw new InvalidOperationException(dev.ErrorText,dev.ExtendedErrorCode);
            return;
        }
        var options=new AddPackageOptions{ExternalLocationUri=new Uri(AppContext.BaseDirectory)};
        var result=await manager.AddPackageByUriAsync(new Uri(Path.Combine(AppContext.BaseDirectory,"Identity.msix")),options);
        if(result.ExtendedErrorCode!=null)throw new InvalidOperationException(result.ErrorText,result.ExtendedErrorCode);
    }
}
