using System.Diagnostics;
using System.Runtime.InteropServices;

sealed partial class AtlasWindow {
    readonly CheckBox navigation=new(){Dock=DockStyle.Fill,Padding=new Padding(8,0,0,0),
        Text="Моя позиция по снимку EFT",ForeColor=Sand};
    Control NavigationBar(){
        var panel=new Panel{Dock=DockStyle.Bottom,Height=54,BackColor=Color.FromArgb(30,37,38)};
        var note=new Label{Dock=DockStyle.Bottom,Height=24,Padding=new Padding(8,0,0,0),
            ForeColor=Color.Gainsboro,Text="Новые снимки EFT удаляются без корзины"};
        var guide=new Button{Dock=DockStyle.Right,Width=114,Text="Как настроить?",FlatStyle=FlatStyle.Flat,
            ForeColor=Color.Aquamarine,Cursor=Cursors.Hand};
        guide.FlatAppearance.BorderSize=0;
        guide.Click+=(_,_)=>MessageBox.Show(this,
            "1. В EFT открой настройки управления. Назначь действию «Скриншот» удобную свободную клавишу, например F6.\n\n"+
            "2. Выбери локацию и включи «Моя позиция по снимку EFT». Карту можно скрыть через Ctrl + Shift + M.\n\n"+
            "3. Вернись в игру и нажми назначенную клавишу. Стрелка показывает позицию и направление на момент снимка.\n\n"+
            "Нужен снимок самой игры. Снимки Steam и Windows не содержат координат EFT.\n\n"+
            "Пока режим включён, распознанные снимки удаляются без корзины даже при скрытой карте.",
            "Как узнать свою позицию",MessageBoxButtons.OK,MessageBoxIcon.Information);
        panel.Controls.Add(navigation);panel.Controls.Add(guide);panel.Controls.Add(note);
        return panel;
    }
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
        StopAuto("Авто выключено");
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
                schedule.Received();
                var now=DateTime.Now;
                var shot=RaidShot.Parse(e.Name!,now);
                if(!Visible)Show();
                int current=++sequence;
                plan.ClearShot();
                if(shot==null){StopAuto("Неизвестный формат");SetShape(0);help.Text="Формат имени неизвестен · снимок сохранён";return;}
                bool onMap=plan.ShowShot(shot.Value,mapKey,now);
                if(!onMap){StopAuto("Вне карты");SetShape(0);}
                string status=onMap?$"{now:HH:mm:ss}   ·   Позиция на момент снимка":"Вне карты · проверь локацию";
                help.Text=status;
                cleaning++;
                try{
                    bool removed=await RaidShot.RemoveNew(e.FullPath,start,token);
                    if(!removed&&!token.IsCancellationRequested&&schedule.Running){
                        StopAuto("PNG сохранён · авто остановлено",true);
                        return;
                    }
                    if(!token.IsCancellationRequested&&current==sequence)
                        help.Text=status+(removed?"   ·   PNG удалён":"   ·   PNG сохранён");
                }catch(OperationCanceledException){}finally{cleaning--;}
            };
            watcher.Error+=(_,_)=>{
                if(token.IsCancellationRequested)return;
                navigation.Checked=false;help.Text="Слежение прервано · включи позицию заново";
            };
            watcher.EnableRaisingEvents=true;
            help.Text="Вернись в EFT и нажми клавишу скриншота игры";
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
