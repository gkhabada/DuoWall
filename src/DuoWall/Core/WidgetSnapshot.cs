using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;

namespace Duo {
 // Shared by the per-user MSI helper and the portable app. No paths from the package or snapshot.
 internal static class WidgetSnapshot {
  internal const string Name="settings-before-6.5.2.bin";
  const string Checked="settings-checked-6.5.2.txt";
  // Order is part of the on-disk format. Each signed length is -1 (absent) or bounded.
  static readonly string[] Names={"widgets-v64.txt","widgets-v63.txt","widgets-v61.txt","widgets-v6.txt",
   "preferences-v4.txt","preferences-v3.txt","preferences.txt","monitors-v5.txt","language.txt",
   "widget-displays-v1.txt","widgets-good-v1.txt"};
  static int Limit(string name){return name=="monitors-v5.txt"?131072:32768;}

  internal static byte[] Read(string path,int limit){
   try{
    if((File.GetAttributes(path)&(FileAttributes.ReparsePoint|FileAttributes.Directory|FileAttributes.Offline))!=0)
     throw new IOException();
    using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)){
     if(f.Length>limit)throw new IOException();
     int length=(int)f.Length;
     var bytes=new BinaryReader(f).ReadBytes(length);
     if(bytes.Length!=length)throw new IOException();
     return bytes;
    }
   }catch(FileNotFoundException){return null;}
  }
  static void Create(string path,byte[] bytes){
   using(var f=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
    f.Write(bytes,0,bytes.Length);
    f.Flush(true);
   }
  }
  internal static string Profile(string local){
   if(string.IsNullOrEmpty(local)||local.Length<3||local[1]!=':'||local[2]!='\\'||local.IndexOf(':',2)>=0)
    throw new IOException();
   var root=new DirectoryInfo(local);
   if(new DriveInfo(root.Root.Name).DriveType!=DriveType.Fixed)throw new IOException();
   var parents=new Stack<DirectoryInfo>();
   for(var d=root;d!=null;d=d.Parent)parents.Push(d);
   foreach(var d in parents)if(!d.Exists||(d.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException();
   string current=Path.Combine(local,"DuoWall");
   foreach(string dir in new[]{current,Path.Combine(local,"DvaVida")}){
    FileAttributes flags;
    try{flags=File.GetAttributes(dir);}catch(FileNotFoundException){continue;}
    if((flags&(FileAttributes.ReparsePoint|FileAttributes.Directory))!=FileAttributes.Directory)throw new IOException();
    if(Names.Any(n=>n!="language.txt"&&File.Exists(Path.Combine(dir,n)))||File.Exists(Path.Combine(dir,Name)))return dir;
   }
   return current;
  }
  static byte[] Capture(string home){
   using(var data=new MemoryStream())
   using(var writer=new BinaryWriter(data)){
    bool any=false;
    foreach(var name in Names){
     var bytes=Read(Path.Combine(home,name),Limit(name));
     writer.Write(bytes==null?-1:bytes.Length);
     if(bytes!=null){writer.Write(bytes);any=true;}
    }
    if(!any)return null;
    using(var sha=SHA256.Create())writer.Write(sha.ComputeHash(data.ToArray()));
    return data.ToArray();
   }
  }
  internal static Dictionary<string,byte[]> Load(string home){
   var result=new Dictionary<string,byte[]>();
   byte[] raw=Read(Path.Combine(home,Name),524288);
   if(raw==null)return result;
   if(raw.Length<32+4*Names.Length)throw new IOException();
   int size=raw.Length-32;
   using(var sha=SHA256.Create())
    if(!sha.ComputeHash(raw,0,size).SequenceEqual(raw.Skip(size)))throw new IOException();
   using(var reader=new BinaryReader(new MemoryStream(raw,0,size,false))){
    foreach(var name in Names){
     int length=reader.ReadInt32();
     if(length==-1)continue;
     if(length<0||length>Limit(name)||length>size-reader.BaseStream.Position)throw new IOException();
     result.Add(name,reader.ReadBytes(length));
    }
    if(reader.BaseStream.Position!=size||result.Count==0)throw new IOException();
   }
   return result;
  }
  internal static void Prepare(string home){
   if(!Directory.Exists(home)||Load(home).Count!=0)return;
   byte[] bytes=Capture(home);
   if(bytes==null)return;
   string path=Path.Combine(home,Name);
   Create(path,bytes);
   if(!bytes.SequenceEqual(Read(path,524288)))throw new IOException();
  }
  // Run once, before the first widget write. A difference is reported, never rolled back blindly.
  internal static bool Verify(string home){
   var marker=Path.Combine(home,Checked);
   var flag=Read(marker,1);
   if(flag!=null)return flag.Length==1&&flag[0]==1;
   Prepare(home);
   var saved=Read(Path.Combine(home,Name),524288);
   var now=Capture(home);
   bool same=saved==null?now==null:now!=null&&saved.SequenceEqual(now);
   Create(marker,new byte[]{1});
   return same;
  }
 }
}
