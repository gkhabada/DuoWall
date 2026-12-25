using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;

namespace Duo {
 // Every folder is scanned once, even when several monitors share it.
 sealed class PhotoIndex {
  internal readonly Palette Colors=new Palette();
  internal readonly Dictionary<string,string[]> Files=new Dictionary<string,string[]>(StringComparer.OrdinalIgnoreCase);
  readonly Dictionary<string,string> ids=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  internal readonly List<SkippedPhoto> Issues=new List<SkippedPhoto>();
  internal int Skipped{get{return Issues.Count;}}
  internal string Key(string file){
   string key;
   return file!=null&&ids.TryGetValue(file,out key)?key:file;
  }
  internal PhotoIndex(IEnumerable<string> folders,string profile,HashSet<string> blocked){
   Colors.Begin(profile);
   foreach(string path in folders.Distinct(StringComparer.OrdinalIgnoreCase)){
    Files[path]=Library.Scan(Local.Folder(path),blocked,Colors,Issues);
   }
   Colors.Finish(true);
   // Only files of the same size can be byte-for-byte copies.
   foreach(var group in Files.Values.SelectMany(x=>x).GroupBy(x=>new FileInfo(x).Length)){
    if(group.Count()<2)continue;
    foreach(var f in group){
     if(!Local.Ordinary(f))throw new IOException(L.T("Файл изменился. Обновляю список.","File changed. Refreshing the list."));
     using(var stream=File.OpenRead(f))
     using(var sha=SHA256.Create()){
      if(stream.Length!=group.Key||stream.Length>67108864)throw new IOException(L.T("Файл изменился. Обновляю список.","File changed. Refreshing the list."));
      ids[f]=BitConverter.ToString(sha.ComputeHash(stream));
     }
    }
   }
   foreach(string folder in Files.Keys.ToArray()){
    var seen=new HashSet<string>();
    Files[folder]=Files[folder].Where(f=>seen.Add(Key(f))).ToArray();
   }
  }
 }

 sealed class Selection {
  readonly Dictionary<string,string> paths=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  internal Selection(IEnumerable<MonitorInfo> monitors,Func<MonitorInfo,string> pick){
   foreach(var m in monitors)paths.Add(m.Id,pick(m));
  }
  internal string At(MonitorInfo m){string f;return paths.TryGetValue(m.Id,out f)?f:null;}
  internal bool Same(Selection other){
   return other!=null&&other.paths.Count==paths.Count&&paths.All(p=>other.paths.ContainsKey(p.Key)&&other.paths[p.Key]==p.Value);
  }
  internal string Missing(){return paths.Values.FirstOrDefault(f=>f!=null&&!File.Exists(f));}
 }
 sealed class ScreenBoard {
  internal sealed class Slot {
   internal MonitorInfo Monitor;
   internal string Folder,Stamp,File;
   internal string[] Deck;
   internal HashSet<string> Used=new HashSet<string>();
   internal HashSet<string> Deferred=new HashSet<string>();
   internal bool CanChange;
  }
  internal readonly Slot[] Slots;
  internal readonly PhotoIndex Index;
  readonly Library pair;
  readonly Options options;
  readonly Random random=new Random();
  readonly string state;
  readonly List<Selection> history=new List<Selection>();
  readonly Stack<Selection> forward=new Stack<Selection>();
  int turn;
  internal Selection Current{get;private set;}
  internal bool Complete{get{return Slots.All(s=>s.File!=null);}}
  internal bool Any{get{return Slots.Any(s=>s.File!=null);}}
  internal int Skipped{get{return Index.Skipped;}}
  internal int Movable{get{return Slots.Count(s=>s.CanChange);}}
  internal Slot Find(MonitorInfo m){return Slots.FirstOrDefault(s=>string.Equals(s.Monitor.Id,m.Id,StringComparison.OrdinalIgnoreCase));}
  internal static string Folder(MonitorInfo m,string wide,string tall,Dictionary<string,string> custom){
   string value;return custom.TryGetValue(m.Key,out value)?value:m.Tall?tall:wide;
  }
  internal ScreenBoard(List<MonitorInfo> monitors,string wide,string tall,Dictionary<string,string> custom,string home,Options o,HashSet<string> blocked){
   if(monitors.Count==0)throw new IOException(L.T("Нет подключённых экранов.","No displays connected."));
   options=o;
   Slots=monitors.Select(m=>new Slot{Monitor=m,Folder=Local.Folder(Folder(m,wide,tall,custom))}).ToArray();
   Index=new PhotoIndex(Slots.Select(s=>s.Folder),home,blocked);
   foreach(var s in Slots){
    s.Deck=Index.Files[s.Folder];
    s.Stamp=Library.Digest(string.Join("\n",s.Deck));
   }
   // Preserve the v4 queue format and ordered combination cycle whenever
   // the two independent orientations have disjoint image sets.
   if(Slots.Length==2&&Slots[0].Monitor.Tall!=Slots[1].Monitor.Tall&&Slots.All(s=>s.Deck.Length>0)
      &&!Slots[0].Deck.Select(Index.Key).Intersect(Slots[1].Deck.Select(Index.Key)).Any()){
    pair=new Library(Slots.First(s=>!s.Monitor.Tall).Folder,Slots.First(s=>s.Monitor.Tall).Folder,home,o,blocked,Index);
   }
   string signature=string.Join("\n",Slots.OrderBy(s=>s.Monitor.Key).Select(s=>s.Monitor.Key+"|"+s.Folder.ToUpperInvariant()));
   state=Path.Combine(home,"queue-v5-"+Library.Digest(signature)+".txt");
  }

  internal void Start(ScreenBoard old){
   if(pair!=null){
    pair.Start(old==null?null:old.pair);
    if(old!=null&&old.pair==null){
     foreach(var s in Slots){
      var prev=old.Find(s.Monitor);
      if(prev==null||prev.Folder!=s.Folder||!s.Deck.Contains(prev.File))continue;
      pair.Select(s.Monitor.Tall,prev.File);
      if(options.Shuffle&&prev.Stamp==s.Stamp)pair.ResumeRound(s.Monitor.Tall,prev.Used);
     }
    }
    FromPair();return;
   }
   turn=random.Next(Slots.Length);
   if(old==null||old.state!=state)ReadState();
   if(old!=null){
    var before=old.NextScreen();
    if(before!=null)SetTurn(before.Key);
    foreach(var s in Slots){
     var previous=old.Find(s.Monitor);
     if(previous==null||previous.Folder!=s.Folder)continue;
     if(s.Deck.Contains(previous.File))s.File=previous.File;
     if(previous.Stamp==s.Stamp){
      s.Used=options.Shuffle&&old.pair!=null
       ?old.pair.Shown(previous.Monitor.Tall):new HashSet<string>(previous.Used);
      s.Deferred=new HashSet<string>(previous.Deferred);
     }
    }
    if(old.state==state&&Slots.All(s=>old.Find(s.Monitor).Stamp==s.Stamp)){
     history.AddRange(old.history.Where(Valid));
     foreach(var item in old.forward.Reverse().Where(Valid))forward.Push(item);
    }
   }
   Choose(true,old);
  }
  bool Valid(Selection item){
   var seen=new HashSet<string>();
   return Slots.All(s=>item.At(s.Monitor)!=null&&seen.Add(Index.Key(item.At(s.Monitor))));
  }
  void SetTurn(string key){
   int i=Array.FindIndex(Slots,s=>s.Monitor.Key==key);
   if(i>=0)turn=i;
  }
  void ReadState(){
   foreach(var line in Local.Lines(state)){
    if(line.StartsWith("N")){SetTurn(line.Substring(1));continue;}
    var fields=line.Split('|');int n;
    if(fields.Length!=4)continue;
    var slot=Slots.FirstOrDefault(s=>s.Monitor.Key==fields[0]);
    if(slot==null||slot.Stamp!=fields[1])continue;
    bool deferred=fields[2]=="D";
    if(!deferred){
     if(!int.TryParse(fields[2],out n)||n<0||n>=slot.Deck.Length)continue;
     slot.File=slot.Deck[n];
    }
    if(fields[3].Length>slot.Deck.Length*5)continue;
    foreach(var entry in fields[3].Split(',')){
     if(int.TryParse(entry,out n)&&n>=0&&n<slot.Deck.Length)(deferred?slot.Deferred:slot.Used).Add(slot.Deck[n]);
    }
   }
  }
  internal void Save(){
   if(pair!=null){pair.Save();return;}
   var lines=new List<string>{"N"+Slots[turn].Monitor.Key};
   foreach(var s in Slots){
    int i=Array.IndexOf(s.Deck,s.File);
    if(i<0)continue;
    var used=Enumerable.Range(0,s.Deck.Length).Where(k=>s.Used.Contains(s.Deck[k]));
    string prefix=s.Monitor.Key+"|"+s.Stamp+"|";
    lines.Add(prefix+i+"|"+string.Join(",",used));
    if(s.Deferred.Count!=0)
     lines.Add(prefix+"D|"+string.Join(",",Enumerable.Range(0,s.Deck.Length).Where(k=>s.Deferred.Contains(s.Deck[k]))));
   }
   Local.Write(state,lines);
  }
  void Snapshot(){
   var next=new Selection(Slots.Select(s=>s.Monitor),m=>Find(m).File);
   if(!next.Same(Current))Current=next;
   var occupied=new HashSet<string>(Slots.Select(s=>Index.Key(s.File)));
   foreach(var s in Slots)s.CanChange=s.Deck.Any(f=>!occupied.Contains(Index.Key(f)));
  }
  void FromPair(){
   foreach(var s in Slots)s.File=pair.Current.At(s.Monitor.Tall);
   Snapshot();
  }
  void Remember(){
   history.Add(Current);if(history.Count>150)history.RemoveAt(0);
   forward.Clear();
  }
  void Assign(Slot s,string file){
   if(file!=null&&file!=s.File&&s.Used.Contains(file)){
    // If the last unseen image was occupied, give it priority once free.
    if(s.Used.Count<s.Deck.Length)
     foreach(var f in s.Deck)if(!s.Used.Contains(f))s.Deferred.Add(f);
    s.Used.Clear();
   }
   s.File=file;
   if(file!=null){s.Used.Add(file);s.Deferred.Remove(file);}
  }
  PhotoTone[] References(IEnumerable<string> files){
   if(!options.Colors)return null;
   return files.Select(Index.Colors.Tone).Where(t=>t!=null).ToArray();
  }
  static bool Seen(Slot s,string file){
   return s.Used.Count<s.Deck.Length&&s.Used.Contains(file);
  }
  // Scale scores for random tie-breaking. Queue priority dominates the
  // combined range of the time and palette preferences.
  const int Scale=65536,Priority=1000;
  int Score(Slot s,string f,PhotoTone[] others,bool keep,int period){
   if(f==s.File)return keep?int.MaxValue:int.MinValue;
   return Rank(s,f,others,period)-(Seen(s,f)?Priority*Scale:0);
  }
  int Rank(Slot s,string f,PhotoTone[] others,int period){
   int value=s.Deferred.Count!=0&&s.Deferred.Contains(f)?Priority:0;
   if(options.Daylight||others!=null){
    var tone=Index.Colors.Tone(f);
    if(tone!=null){
     if(options.Daylight)value+=tone.Score(period);
     if(others!=null&&others.Length>0){
      int sum=0;
      foreach(var other in others)sum+=tone.Similarity(other);
      value+=sum/others.Length;
     }
    }
   }
   // Fractional jitter breaks ties even on thousands of identical scores.
   return value*Scale+(options.Shuffle?random.Next(47*Scale):0);
  }
  string Pick(Slot s,PhotoTone[] others,HashSet<string> occupied,int period,bool freshOnly){
   string best=null;int score=int.MinValue;
   foreach(string file in s.Deck){
    if(file==s.File||(freshOnly&&Seen(s,file))||occupied.Contains(Index.Key(file)))continue;
    int rank=Rank(s,file,others,period);
    if(rank>score){best=file;score=rank;}
   }
   return best;
  }
  // Common case: one linear pass per monitor, without sorting the albums.
  // Leave the actual queues untouched until a complete set has been found.
  bool TryFresh(Slot[] sorted,int period){
   var chosen=new List<string>(Slots.Length);
   var occupied=new HashSet<string>();
   foreach(var slot in sorted){
    string file=slot.Deck.Length==1?slot.Deck[0]:Pick(slot,References(chosen),occupied,period,true);
    if(file==null||!occupied.Add(Index.Key(file)))return false;
    chosen.Add(file);
   }
   for(int i=0;i<sorted.Length;i++)Assign(sorted[i],chosen[i]);
   Snapshot();return true;
  }
  // Prefer free photos. If a folder is restrictive, move an earlier choice
  // along an augmenting path instead of giving two screens the same photo.
  bool Match(Slot s,Dictionary<Slot,string[]> order,Dictionary<string,Slot> owner,
             Dictionary<Slot,string> result,HashSet<string> visited,bool allowCurrent){
   foreach(var f in order[s]){
    if(!allowCurrent&&f==s.File&&s.Deck.Length>1)continue;
    string key=Index.Key(f);
    if(owner.ContainsKey(key)||!visited.Add(key))continue;
    result[s]=f;owner[key]=s;return true;
   }
   foreach(var f in order[s]){
    if(!allowCurrent&&f==s.File&&s.Deck.Length>1)continue;
    string key=Index.Key(f);Slot other;
    if(!visited.Add(key)||!owner.TryGetValue(key,out other)||!order.ContainsKey(other))continue;
    if(Match(other,order,owner,result,visited,allowCurrent)){
     result[s]=f;owner[key]=s;return true;
    }
   }
   return false;
  }
  void Choose(bool keep,ScreenBoard old=null){
   int period=Palette.Period(DateTime.Now.Hour);
   var sorted=Slots.OrderBy(s=>keep&&s.File!=null?0:1)
    .ThenBy(s=>options.Shuffle&&s.Used.Count<s.Deck.Length?s.Deck.Length-s.Used.Count:s.Deck.Length).ToArray();
   if(!keep&&TryFresh(sorted,period))return;
   var order=new Dictionary<Slot,string[]>();
   var result=new Dictionary<Slot,string>();
   var owner=new Dictionary<string,Slot>();
   if(keep&&Complete&&Slots.Select(s=>Index.Key(s.File)).Distinct().Count()==Slots.Length){
    foreach(var s in Slots)s.Used.Add(s.File);
    Snapshot();return;
   }
   // A saved layout can request an image that is now in use. Reserve live
   // assignments first, leaving them out of the search until needed.
   if(old!=null)foreach(var s in Slots){
    if(s.File==null||old.Current.At(s.Monitor)!=s.File)continue;
    var key=Index.Key(s.File);
    if(owner.ContainsKey(key))continue;
    owner.Add(key,s);result.Add(s,s.File);
   }
   foreach(var s in sorted){
    if(result.ContainsKey(s))continue;
    var reference=References(result.Values);
    // Try reassigning an earlier screen's pick before allowing a repeat.
    order[s]=s.Deck.Where(f=>keep||!Seen(s,f)).OrderByDescending(f=>Score(s,f,reference,keep,period)).ToArray();
    Match(s,order,owner,result,new HashSet<string>(),keep);
   }
   if(!keep&&result.Count<Slots.Length){
    foreach(var s in sorted){
     var reference=References(result.Where(p=>p.Key!=s).Select(p=>p.Value));
     order[s]=s.Deck.OrderByDescending(f=>Score(s,f,reference,false,period)).ToArray();
    }
    foreach(var s in sorted)if(!result.ContainsKey(s))Match(s,order,owner,result,new HashSet<string>(),false);
   }
   if(result.Count<Slots.Length){
    // A restricted folder may force a swap. Relax reservations only
    // after trying every assignment with the active displays unchanged.
    foreach(var s in sorted)if(!order.ContainsKey(s))
     order[s]=s.Deck.OrderByDescending(f=>Score(s,f,null,true,period)).ToArray();
    foreach(var s in sorted)if(!result.ContainsKey(s))Match(s,order,owner,result,new HashSet<string>(),true);
   }
   foreach(var s in Slots){string file;result.TryGetValue(s,out file);Assign(s,file);}
   Snapshot();
  }
  internal void Single(MonitorInfo m){
   var slot=Find(m);
   if(slot==null||!slot.CanChange)return;
   if(pair!=null){pair.Single(m.Tall);FromPair();return;}
   var used=new HashSet<string>(Slots.Select(s=>Index.Key(s.File)));
   var others=References(Slots.Where(s=>s!=slot).Select(s=>s.File));
   int period=Palette.Period(DateTime.Now.Hour);
   var best=Pick(slot,others,used,period,true)??Pick(slot,others,used,period,false);
   if(best!=null){Remember();Assign(slot,best);Snapshot();}
  }
  internal void Step(bool prev,bool requireBoth=true){
   if(pair!=null){pair.Step(prev,requireBoth);FromPair();return;}
   if(prev&&history.Count==0)return;
   // A single-monitor redo must not swallow a group change.
   if(prev||(forward.Count>0&&(!requireBoth||Slots.All(s=>s.Deck.Length<=1||forward.Peek().At(s.Monitor)!=s.File)))){
    Selection target;
    if(prev){forward.Push(Current);target=history.Last();history.RemoveAt(history.Count-1);}
    else{history.Add(Current);target=forward.Pop();}
    foreach(var s in Slots)Assign(s,target.At(s.Monitor));
    Snapshot();return;
   }
   Remember();Choose(false);
  }
  internal void Rebase(){
   if(pair!=null){pair.Rebase();return;}
   history.Clear();forward.Clear();
   foreach(var s in Slots){s.Used.Clear();s.Deferred.Clear();if(s.File!=null)s.Used.Add(s.File);}
  }
  internal void Remix(){
   if(pair!=null){pair.Remix();FromPair();return;}
   Rebase();Choose(false);
  }
  internal MonitorInfo NextScreen(bool single=false){
   if((!single&&!options.Alternate)||!Complete)return null;
   if(pair!=null){
    bool? tall=pair.NextScreen(true,true,single);
    return tall.HasValue?Slots.First(s=>s.Monitor.Tall==tall).Monitor:null;
   }
   for(int i=0;i<Slots.Length;i++){
    var s=Slots[(turn+i)%Slots.Length];
    if(s.CanChange)return s.Monitor;
   }
   return null;
  }
  internal void AdvanceTimer(bool single=false){
   if(!Complete)return;
   if(pair!=null){pair.AdvanceTimer(true,true,single);FromPair();return;}
   if(!single&&!options.Alternate){Step(false);return;}
   var m=NextScreen(single);
   if(m==null)return;
   Single(m);turn=(Array.FindIndex(Slots,s=>s.Monitor.Id==m.Id)+1)%Slots.Length;
  }
 }
}
