using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;

static class UpdateTests{
    static Release Fixture(byte[] data)=>new(new Version(1,2,3),data.Length,Convert.ToHexString(SHA256.HashData(data)));
    public static async Task Verify(){
        byte[] bytes=[1,2,3,4];
        var r=Fixture(bytes);
        var json=JsonSerializer.SerializeToElement(new{tag_name="v1.2.3",draft=false,prerelease=false,
            assets=new[]{new{name="TarkovPlus.exe",digest="sha256:"+r.Digest,size=r.Size}}});
        if(Release.Parse(json,new Version(1,2,2))!=r||Release.Parse(json,r.Version)!=null||
           Release.Parse(json,new Version(1,2,4))!=null)throw new Exception("version");
        var folder=Directory.CreateTempSubdirectory("tpp-update-");
        try{
            var path=Path.Combine(folder.FullName,"test.exe");
            await File.WriteAllTextAsync(path,"old");
            foreach(byte[] wrong in new byte[][]{[1,2],[4,3,2,1],[1,2,3,4,5]}){
                try{await r.Stage(new MemoryStream(wrong),path,null,default);throw new Exception("accepted bad file");}
                catch(InvalidDataException){}
            }
            var stage=await r.Stage(new MemoryStream(bytes),path,null,default);
            try{Release.Install(path,stage,_=>throw new IOException("fixture"));}catch(IOException){}
            if(File.ReadAllText(path)!="old"||!File.Exists(stage))throw new Exception("rollback");
            Release.Install(path,stage,_=>{});
            if(!File.ReadAllBytes(path).SequenceEqual(bytes))throw new Exception("replacement");
            Console.WriteLine("Update checks passed");
        }finally{folder.Delete(true);}
    }
    public static async Task Windows(){
        var root=Directory.CreateTempSubdirectory("Tarkov Plus ");
        var path=Path.Combine(root.FullName,"TarkovPlus.exe");
        File.Copy("dist/TarkovPlus.exe",path);
        using var old=Process.Start(new ProcessStartInfo(path){UseShellExecute=false})!;
        Process? next=null;
        try{
            if(!old.WaitForInputIdle(45000))throw new Exception("startup");
            await Task.Delay(6000);
            old.Refresh();
            var cpu=old.TotalProcessorTime;
            var timer=Stopwatch.StartNew();
            await Task.Delay(10000);
            old.Refresh();
            Console.WriteLine($"Idle sample: working set {old.WorkingSet64/1048576} MiB, private {old.PrivateMemorySize64/1048576} MiB, CPU {(old.TotalProcessorTime-cpu).TotalSeconds/timer.Elapsed.TotalSeconds/Environment.ProcessorCount:P2}, cores {Environment.ProcessorCount}");
            var bytes=File.ReadAllBytes(path);
            var staged=await Fixture(bytes).Stage(new MemoryStream(bytes),path,null,default);
            Release.Install(path,staged,exe=>next=Process.Start(new ProcessStartInfo(exe,"--updated"){UseShellExecute=false}));
            old.CloseMainWindow();
            if(!old.WaitForExit(10000)||next==null||!next.WaitForInputIdle(45000))throw new Exception("restart");
            for(int n=0;n<40;n++){
                next.Refresh();
                if(next.MainWindowTitle.StartsWith("Tarkov++")&&next.Responding){
                    Console.WriteLine("Running EXE replacement and restart passed");
                    return;
                }
                await Task.Delay(250);
            }
            throw new Exception("window missing");
        }finally{
            foreach(var p in new[]{old,next})if(p!=null&&!p.HasExited){p.Kill();p.WaitForExit();}
            next?.Dispose();
            // The Windows runner may briefly hold the executable after process exit.
            for(int retry=0;;retry++){
                try{root.Delete(true);break;}
                catch(IOException ex) when((ex.HResult&65535)==32&&retry<12){await Task.Delay(250);}
            }
        }
    }
}
