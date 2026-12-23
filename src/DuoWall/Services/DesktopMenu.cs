using System;
using System.IO;
using Microsoft.Win32;

namespace Duo {
 // The command is a fixed verb with no paths or arguments from the shell.
 internal static class DesktopMenu {
  internal const string Signal=@"Local\DuoWall.Next.61";
  const string Parent=@"Software\Classes\DesktopBackground\shell";
  const string Key="DuoWall.Next";
  internal static string Command(string exe){
   if(String.IsNullOrWhiteSpace(exe)||exe.IndexOfAny(new[]{'"','%','\r','\n'})>=0)throw new IOException();
   return "\""+exe+"\" /next";
  }
  internal static bool Matches(object raw,RegistryValueKind kind,string exe){
   return kind==RegistryValueKind.String&&String.Equals(raw as string,Command(exe),StringComparison.OrdinalIgnoreCase);
  }
  static bool Owned(RegistryKey key,string exe){
   if(key==null||key.SubKeyCount!=1||key.ValueCount!=2)return false;
   using(var cmd=key.OpenSubKey("command")){
    if(cmd==null||cmd.ValueCount!=1||cmd.SubKeyCount!=0)return false;
    object raw=cmd.GetValue("",null,RegistryValueOptions.DoNotExpandEnvironmentNames);
    return raw!=null&&Matches(raw,cmd.GetValueKind(""),exe)&&key.GetValue("Icon",null,RegistryValueOptions.DoNotExpandEnvironmentNames) as string=="\""+exe+"\",0"&&ValidTitle(key.GetValue("",null,RegistryValueOptions.DoNotExpandEnvironmentNames));
   }
  }
  static bool ValidTitle(object value){
   string text=value as string;
   return text=="Следующий фон DuoWall"||text=="Next DuoWall wallpaper";
  }
  internal static bool Enabled(string exe){
   try{using(var key=Registry.CurrentUser.OpenSubKey(Parent+"\\"+Key))return Owned(key,exe);}
   catch(Exception){return false;}
  }
  internal static bool Enable(string exe,string label){
   string command=Command(exe);
   using(var parent=Registry.CurrentUser.CreateSubKey(Parent)){
    using(var existing=parent.OpenSubKey(Key))if(existing!=null)return Owned(existing,exe);
    using(var key=parent.CreateSubKey(Key)){
     if(key.ValueCount!=0||key.SubKeyCount!=0)return false;
     key.SetValue("Icon","\""+exe+"\",0",RegistryValueKind.String);
     key.SetValue("",label,RegistryValueKind.String);
     using(var cmd=key.CreateSubKey("command"))cmd.SetValue("",command,RegistryValueKind.String);
     return Owned(key,exe);
    }
   }
  }
  internal static bool Remove(string exe){
   using(var parent=Registry.CurrentUser.OpenSubKey(Parent,true)){
    if(parent==null)return true;
    using(var key=parent.OpenSubKey(Key,true)){
     if(key==null)return true;
     if(!Owned(key,exe))return false;
     key.DeleteSubKey("command",false);
    }
    parent.DeleteSubKey(Key,false);
    return true;
   }
  }
 }
}
