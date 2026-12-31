static class RaidShotTests{
    public static async Task Run(){
        string suffix="_-55.45, 2.30, 102.73_0.00000, -0.85211, 0.00000, 0.52335_13.07 (0).png";
        var now=DateTime.Now;
        var name=now.ToString("yyyy-MM-dd'['HH-mm']'",System.Globalization.CultureInfo.InvariantCulture)+suffix;
        var shot=RaidShot.Parse(name,now)!.Value;
        var p=shot.Project("customs")!.Value;
        if(Math.Abs(p.U-.70416)>.001||Math.Abs(p.V-.75318)>.001||p.DU<=0||p.DV>=0||
            shot.Project("factory")!=null||RaidShot.Parse(name,now.AddHours(1))!=null||
            RaidShot.Parse("holiday.png",now)!=null||RaidShot.Parse(name.Replace("-0.85211","0"),now)!=null)
            throw new Exception("Invalid position");
        if(new RaidShot(0,0,0,1).Project("factory")!.Value.DU>=0||
           new RaidShot(-200,-350,0,1).Project("the-lab")!.Value.DU<=0)throw new Exception("Map rotation");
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
