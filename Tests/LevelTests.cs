static class LevelTests {
 public static void Check(){
    if(new RaidShot(193,175,0,1,3.8f).FloorAt("customs")!=2||
       new RaidShot(193,175,0,1,6.8f).FloorAt("customs")!=3||
       new RaidShot(10,10,0,1,3.8f).FloorAt("customs")!=0||
       new RaidShot(1,1,0,1,-2).FloorAt("factory")!=-1)throw new Exception("Floor bounds");
    var target=Destination.For("customs",0).First(d=>d.Type=="lock"&&d.Name.Contains("220"));
    byte[] room=[1,1,0,1,1, 1,1,0,1,1, 1,1,0,1,1, 1,1,0,1,1, 1,1,1,1,1];
    var mesh=new BuildingRoute(5,5,[0],[room],5,5);
    var to=target with {U=.9f,V=.1f,Floor=0};
    var around=mesh.Find(.1f,.1f,0,to,default);
    if(around==null||!around.Points.Any(p=>p.V>.8f))throw new Exception("Wall");
    room[22]=0;
    if(mesh.Find(.1f,.1f,0,to,default)!=null)throw new Exception("Closed passage");
    var corner=new BuildingRoute(2,2,[0],[[1,0,0,1]],2,2);
    if(corner.Find(.1f,.1f,0,to with{V=.9f},default)!=null)throw new Exception("Diagonal");
    var disconnected=new BuildingRoute(2,2,[0,2],[[3,1,1,1],[1,1,1,3]],2,2);
    if(disconnected.Find(.1f,.1f,0,to with{Floor=2},default)!=null)throw new Exception("Unmatched stairs");
    foreach(var key in new[]{"factory","customs","streets-of-tarkov","shoreline"}){
        var nav=BuildingRoute.Open(key)!;
        var d=Destination.For(key,0).First(d=>d.Type=="lock"&&d.Floor>=2);
        var (_,h)=RaidShot.Extents(key);
        var r=nav.Find(d.U,d.V-12/h,0,d,default);
        if(r==null||r.Transition<=0||r.Points[^1].Floor!=d.Floor)throw new Exception(key+" stairs");
        foreach(var p in r.Points)if(p.Surface is 0 or 4)throw new Exception("Blocked route");
        Console.WriteLine($"{key} {d.Name} {r.Hint}");
    }
    var dir=Directory.CreateTempSubdirectory();
    try{
        var tracks=new PersonalTracks("customs",dir.FullName);
        tracks.Begin();WalkPoint first=new(target.U-.004f,target.V,0,2);
        tracks.Append(first,0);tracks.Append(new(target.U,target.V,2,2),1000);
        if(!tracks.Finish()||new PersonalTracks("customs",dir.FullName).Follow(first,target)==null)throw new Exception("Trail");
    }finally{dir.Delete(true);}
 }
}
