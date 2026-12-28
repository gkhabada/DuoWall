using System;
using System.IO;
using Microsoft.Win32;

namespace Duo {
 internal static class StartupCleanup {
  const string RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
  const string Name="DuoWall";

  internal static void RemoveIfOwned(string local,object value,RegistryValueKind kind,Action remove){
   if(String.IsNullOrEmpty(local)||kind!=RegistryValueKind.String)return;
   string exe=Path.Combine(local,"Programs","DuoWall","DuoWall.exe");
   if(String.Equals(value as string,"\""+exe+"\" /auto",StringComparison.OrdinalIgnoreCase))remove();
  }

  // This binary is embedded in the MSI only. Never run or expand a registry command.
  static int Main(string[] args){
   if(args.Length!=1||(args[0]!="/uninstall"&&args[0]!="/backup"))return 1;
   try{
    string local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData,
     Environment.SpecialFolderOption.DoNotVerify);
    if(args[0]=="/backup"){
     WidgetSnapshot.Prepare(WidgetSnapshot.Profile(local));
     return 0;
    }
    if(!String.IsNullOrEmpty(local))DesktopMenu.Remove(Path.Combine(local,"Programs","DuoWall","DuoWall.exe"));
    using(var key=Registry.CurrentUser.OpenSubKey(RunKey,true)){
     if(key==null)return 0;
     var value=key.GetValue(Name,null,RegistryValueOptions.DoNotExpandEnvironmentNames);
     if(value==null)return 0;
     RemoveIfOwned(local,value,key.GetValueKind(Name),delegate{key.DeleteValue(Name,false);});
    }
    return 0;
   }catch(IOException){return 1;}
   catch(UnauthorizedAccessException){return 1;}
   catch(System.Security.SecurityException){return 1;}
  }
 }
}
