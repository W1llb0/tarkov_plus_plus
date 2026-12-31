using System.Runtime.InteropServices;

sealed partial class AtlasWindow {
    readonly System.Windows.Forms.Timer pulse=new(){Interval=50};
    readonly ShotSchedule schedule=new();
    readonly ComboBox interval=Choice("Интервал"),shotKey=Choice("Клавиша снимка EFT");
    readonly Button auto=new(){Dock=DockStyle.Fill,FlatStyle=FlatStyle.Flat,ForeColor=Color.Aquamarine,Text="Запустить авто"};
    int cleaning;
    internal Keys PriceKey=Keys.F8;
    static ComboBox Choice(string title)=>new(){AccessibleName=title,DropDownStyle=ComboBoxStyle.DropDownList,
        FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(43,54,52),ForeColor=Color.White,Dock=DockStyle.Fill};
    int Seconds=>interval.SelectedIndex+1;
    Keys CaptureKey=>(Keys)shotKey.SelectedItem!;
    Control AutoBar(){
        var row=new TableLayoutPanel{Height=38,Dock=DockStyle.Bottom,ColumnCount=4,RowCount=1,Padding=new Padding(5,1,5,1)};
        foreach(int width in new[]{74,68,72})row.ColumnStyles.Add(new(SizeType.Absolute,width));
        row.ColumnStyles.Add(new(SizeType.Percent,100));
        var title=new Label{Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,Text="Вручную",ForeColor=Sand};
        for(int i=1;i<=30;i++)interval.Items.Add(i+" с");
        interval.SelectedIndex=0;
        for(Keys key=Keys.F1;key<=Keys.F12;key++)shotKey.Items.Add(key);
        shotKey.SelectedItem=Keys.F6;
        details.SetToolTip(shotKey,"Выбери ту же клавишу, что и у скриншота в настройках EFT");
        details.SetToolTip(interval,"Минимальный интервал между снимками");
        row.Controls.Add(title);row.Controls.Add(shotKey);row.Controls.Add(interval);row.Controls.Add(auto);
        auto.FlatAppearance.BorderColor=Color.FromArgb(60,102,90);
        auto.Click+=(_,_)=>{
            if(schedule.Running){StopAuto("Авто выключено · снимки вручную");return;}
            if(PriceKey==CaptureKey){help.Text="Эта клавиша занята проверкой цен";return;}
            if(MessageBox.Show(this,$"В EFT назначь {CaptureKey} только на скриншот. Пока карта видна, программа будет нажимать {CaptureKey} каждые {Seconds} с в активном окне EFT, включая меню.\n\nАвто использует обзорную карту. Новые распознанные PNG удаляются без корзины. Автонажатия могут нарушать правила игры.\n\nCtrl + Shift + M скрывает карту и останавливает авто. Запустить?",
                "Автоснимки EFT",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            navigation.Checked=true;
            if(watcher==null||!navigation.Checked)return;
            plan.ClearShot();
            schedule.Start(Environment.TickCount64,Seconds);
            pulse.Start();ApplyAutoState();
            help.Text="Авто включено · вернись в EFT";
        };
        pulse.Tick+=(_,_)=>AutoTick();
        VisibleChanged+=(_,_)=>{if(!Visible&&schedule.Running)StopAuto("Авто выключено · карта скрыта");};
        auto.TextChanged+=(_,_)=>title.Text=schedule.Running?"Авто":"Вручную";
        return row;
    }
    void ApplyAutoState(){
        bool on=schedule.Running;
        interval.Enabled=shotKey.Enabled=!on;
        auto.Text=on?"Остановить авто":"Запустить авто";
        auto.ForeColor=on?Sand:Color.Aquamarine;
        plan.AutoSeconds=on?Seconds:0;
        plan.DisplayLevel();
    }
    void StopAuto(string reason,bool error=false){
        if(!schedule.Running&&plan.AutoSeconds==0)return;
        pulse.Stop();schedule.Stop();plan.ClearShot();ApplyAutoState();
        if(error)SetShape(0);
        help.Text=reason;
    }
    // Windows x64 INPUT contains a DWORD, padding and a 32-byte union.
    [StructLayout(LayoutKind.Explicit,Size=40)]
    struct Input {
        [FieldOffset(0)]public uint Type;
        [FieldOffset(8)]public ushort VirtualKey;
        [FieldOffset(12)]public uint Flags;
    }
    [DllImport("user32.dll")]static extern uint SendInput(uint count,Input[] inputs,int size);
    [DllImport("user32.dll")]static extern short GetAsyncKeyState(int key);
    static bool Down(Keys key)=>GetAsyncKeyState((int)key)<0;
    bool Ready()=>Visible&&navigation.Checked&&watcher!=null&&PriceKey!=CaptureKey&&
        !Down(Keys.ControlKey)&&!Down(Keys.Menu)&&!Down(Keys.ShiftKey)&&!Down(Keys.LWin)&&!Down(Keys.RWin)&&!Down(CaptureKey)&&InRaidWindow();
    void AutoTick(){
        if(!schedule.Running)return;
        if(PriceKey==CaptureKey){StopAuto("Авто остановлено · клавиша занята",true);return;}
        var now=Environment.TickCount64;
        if(!schedule.Pending&&!schedule.Due(now))return;
        switch(schedule.Tick(now,Seconds,Ready(),cleaning>0)){
            case ShotSchedule.Step.Timeout:
                StopAuto("Нет снимка · проверь "+CaptureKey+" в настройках EFT",true);return;
            case ShotSchedule.Step.Capture:
                Input press=new(){Type=1,VirtualKey=(ushort)CaptureKey};
                Input release=press;release.Flags=2;
                if(!Ready()){schedule.Received();return;}
                uint sent=SendInput(2,[press,release],Marshal.SizeOf<Input>());
                if(sent!=2){
                    if(sent==1)SendInput(1,[release],Marshal.SizeOf<Input>());
                    StopAuto("Windows не отправила клавишу · авто остановлено",true);
                }
                return;
        }
    }
    sealed partial class PlanCanvas {
        public int AutoSeconds;
        public string MapId="";
        Bitmap? field;
        int fieldLevel=int.MinValue;
        public string ChartKey=>Level==0?MapId:MapId+"_"+Level;
        Bitmap Field(){
            if(field!=null&&fieldLevel==Level)return field;
            field?.Dispose();field=null;fieldLevel=Level;
            var customPath=File.Exists(CustomPath(ChartKey))?CustomPath(ChartKey):CustomPath(MapId);
            if(File.Exists(customPath)){
                try{using var custom=Image.FromFile(customPath);return field=new Bitmap(custom);}
                catch(Exception e) when(e is IOException or UnauthorizedAccessException or OutOfMemoryException or ArgumentException){}
            }
            using var stream=Asset(MapId+".jpg");
            using var image=Image.FromStream(stream);
            return field=new Bitmap(image);
        }
    }
}
