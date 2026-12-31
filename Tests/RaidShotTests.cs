static class RaidShotTests{
    public static async Task Run(){
        for(int seconds=1;seconds<=30;seconds++){
            var cycle=new ShotSchedule();
            int ms=seconds*1000;
            void Check(long t,bool ready,bool busy,ShotSchedule.Step expected){
                if(cycle.Tick(t,seconds,ready,busy)!=expected)throw new Exception("Schedule "+seconds+" @ "+t);
            }
            Check(0,true,false,ShotSchedule.Step.Wait);
            cycle.Start(0,seconds);
            Check(ms-1,true,false,ShotSchedule.Step.Wait);
            Check(ms,true,false,ShotSchedule.Step.Capture);
            Check(ms+1500,true,false,ShotSchedule.Step.Wait);
            cycle.Received();
            Check(ms*2+2000,true,true,ShotSchedule.Step.Wait);
            Check(ms*2+2100,false,false,ShotSchedule.Step.Wait);
            Check(ms*2+2500,true,false,ShotSchedule.Step.Capture);
            Check(ms*2+8500,true,false,ShotSchedule.Step.Timeout);
            Check(ms*4+10000,true,false,ShotSchedule.Step.Wait);
            cycle.Start(0,seconds);cycle.Stop();
            Check(ms,true,false,ShotSchedule.Step.Wait);
        }
        string suffix="_-55.45, 2.30, 102.73_0.00000, -0.85211, 0.00000, 0.52335_13.07 (0).png";
        var now=DateTime.Now;
        var name=now.ToString("yyyy-MM-dd'['HH-mm']'",System.Globalization.CultureInfo.InvariantCulture)+suffix;
        var shot=RaidShot.Parse(name,now)!.Value;
        if(shot.Y!=2.3f)throw new Exception("Elevation missing");
        var room=Destination.Find(Destination.For("streets-of-tarkov",0),"дверь 215",null).First();
        if(room.Type!="lock"||room.Height==null||!room.Vertical(shot).Contains("↑"))throw new Exception("Door height");
        var p=shot.Project("customs")!.Value;
        if(Math.Abs(p.U-.70416)>.001||Math.Abs(p.V-.75318)>.001||p.DU<=0||p.DV>=0||
            shot.Project("factory")!=null||RaidShot.Parse(name,now.AddHours(1))!=null||
            RaidShot.Parse("holiday.png",now)!=null||RaidShot.Parse(name.Replace("-0.85211","0"),now)!=null)
            throw new Exception("Invalid position");
        if(new RaidShot(0,0,0,1).Project("factory")!.Value.DU>=0||
           new RaidShot(-200,-350,0,1).Project("the-lab")!.Value.DU<=0)throw new Exception("Map rotation");
        for(int mode=0;mode<3;mode++){
            var goals=Destination.For("reserve",mode);
            var exit=Destination.Find(goals,"выход D2",null).First();
            if(exit.Name!="Д-2"||exit.Floor!=-1||!Destination.Find(goals,"ревизия",null).Any())throw new Exception("Search");
            var east=exit.Guide(new(exit.X-100,exit.Z,0,1));
            if(Math.Abs(east.Meters-100)>.01||Math.Abs(east.Angle-90)>.01||
                exit.Guide(new(exit.X+100,exit.Z,0,1)).Angle!=-90)throw new Exception("Bearing");
            foreach(var key in new[]{"customs","reserve","factory","the-lab","woods","shoreline","ground-zero","lighthouse","interchange","streets-of-tarkov"}){
                foreach(var d in Destination.For(key,mode)){
                    if(d.U<0||d.U>1||d.V<0||d.V>1)continue;
                    var m=new RaidShot(d.X,d.Z,0,1).Project(key);
                    if(m==null||Math.Abs(m.Value.U-d.U)>.001||Math.Abs(m.Value.V-d.V)>.001)throw new Exception(key+" "+d.Name);
                }
            }
        }
        var dir=Directory.CreateTempSubdirectory();
        try{
            var path=Path.Combine(dir.FullName,name);
            File.WriteAllText(path,"fixture");
            if(await RaidShot.RemoveNew(path,DateTime.UtcNow.AddMinutes(1),default)||!File.Exists(path))throw new Exception("Old file");
            if(!await RaidShot.RemoveNew(path,DateTime.UtcNow.AddSeconds(-10),default)||File.Exists(path))throw new Exception("Cleanup");
        }finally{dir.Delete(true);}
        Console.WriteLine("Screenshot tests passed");
    }
}
