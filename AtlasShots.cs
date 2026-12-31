using System.Diagnostics;
using System.Runtime.InteropServices;

sealed partial class AtlasWindow {
    readonly CheckBox navigation=new(){Dock=DockStyle.Bottom,Height=30,Padding=new Padding(8,0,0,0),
        Text="PrtSc   ·   Показать позицию и удалить новый снимок EFT",ForeColor=Sand};
    FileSystemWatcher? watcher;
    CancellationTokenSource? session;
    int sequence;
    string mapKey="";
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window,out int pid);
    static bool InRaidWindow(){
        try{
            GetWindowThreadProcessId(GetForegroundWindow(),out var pid);
            using var process=Process.GetProcessById(pid);
            return process.ProcessName.Equals("EscapeFromTarkov",StringComparison.OrdinalIgnoreCase);
        }catch(Exception e) when(e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception){return false;}
    }
    void StopWatching(){
        watcher?.Dispose();watcher=null;
        session?.Cancel();session?.Dispose();session=null;
        sequence++;
    }
    void NavigationChanged(object? sender,EventArgs args){
        StopWatching();
        plan.ClearShot();
        if(!navigation.Checked)return;
        var docs=Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        if(string.IsNullOrEmpty(docs)){navigation.Checked=false;help.Text="Папка документов недоступна";return;}
        var dir=Path.Combine(docs,"Escape from Tarkov","Screenshots");
        WatchShots(dir,InRaidWindow);
    }
    void WatchShots(string dir,Func<bool> active){
        try{
            Directory.CreateDirectory(dir);
            session=new();
            var token=session.Token;
            var start=DateTime.UtcNow;
            var existing=Directory.EnumerateFiles(dir,"*.png").Select(Path.GetFileName).ToHashSet(StringComparer.OrdinalIgnoreCase);
            watcher=new(dir,"*.png"){NotifyFilter=NotifyFilters.FileName,SynchronizingObject=this};
            watcher.Created+=async (_,e)=>{
                if(token.IsCancellationRequested||existing.Contains(e.Name)||!active())return;
                var now=DateTime.Now;
                var shot=RaidShot.Parse(e.Name!,now);
                if(!Visible)Show();
                int current=++sequence;
                plan.ClearShot();
                if(shot==null){help.Text="Формат имени неизвестен · снимок сохранён";return;}
                bool onMap=plan.ShowShot(shot.Value,mapKey,now);
                string status=onMap?$"{now:HH:mm:ss}   ·   Позиция на момент снимка":"Вне карты · проверь локацию";
                help.Text=status;
                try{
                    bool removed=await RaidShot.RemoveNew(e.FullPath,start,token);
                    if(!token.IsCancellationRequested&&current==sequence)
                        help.Text=status+(removed?"   ·   PNG удалён":"   ·   PNG сохранён");
                }catch(OperationCanceledException){}
            };
            watcher.Error+=(_,_)=>{
                if(token.IsCancellationRequested)return;
                navigation.Checked=false;help.Text="Слежение прервано · включи PrtSc заново";
            };
            watcher.EnableRaisingEvents=true;
            help.Text="Выбери карту и нажми PrtSc в EFT · работает и при скрытой карте";
        }catch(Exception e) when(e is IOException or UnauthorizedAccessException or ArgumentException or System.ComponentModel.Win32Exception){
            navigation.Checked=false;help.Text="Нет доступа к Документы ↠ Escape from Tarkov ↠ Screenshots";
        }
    }

    public async Task VerifyShots(){
        var dir=Directory.CreateTempSubdirectory();
        try{
            string stamp=DateTime.Now.ToString("yyyy-MM-dd'['HH-mm']'",System.Globalization.CultureInfo.InvariantCulture);
            string file=Path.Combine(dir.FullName,stamp+"_163.00, 0.00, -35.00_0.00000, -0.92388, 0.00000, 0.38268_0.00 (0).png");
            var old=file.Replace("(0).png","(1).png");
            File.WriteAllText(old,"old");
            Hide();
            WatchShots(dir.FullName,()=>true);
            File.WriteAllText(file,"fixture");
            for(int i=0;i<80&&File.Exists(file);i++)await Task.Delay(100);
            if(!Visible||!File.Exists(old)||File.Exists(file)||!help.Text.Contains("PNG удалён"))
                throw new Exception("Shot event: "+help.Text);
        }finally{StopWatching();dir.Delete(true);}
    }
}
