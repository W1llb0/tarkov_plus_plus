using System.Runtime.InteropServices;
using System.Text.Json;

static class Program {
    [STAThread] static void Main(){
        using var mutex=new Mutex(true,@"Local\TarkovPlusPrice",out bool first);
        if(!first&&Environment.GetCommandLineArgs().Contains("--updated")){
            try{first=mutex.WaitOne(TimeSpan.FromSeconds(12));}catch(AbandonedMutexException){first=true;}
        }
        if(!first){MessageBox.Show("Tarkov++ уже запущен. Проверьте панель задач.");return;}
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        if(Environment.GetCommandLineArgs().Contains("--ui-test")){
            Application.ThreadException+=(_,e)=>{File.WriteAllText("ui-failure.txt",e.Exception.ToString());Environment.Exit(5);};
        }
        try{Application.Run(new Dashboard());}finally{mutex.ReleaseMutex();}
    }
}

partial class Dashboard:Form {
    readonly Hotkeys shortcuts=new();
    readonly Button scanButton=new();
    int checks;
    static readonly string Folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"TarkovPlus");
    static readonly Color Ink=Color.FromArgb(15,18,21),Surface=Color.FromArgb(26,31,36),Field=Color.FromArgb(38,45,51),
        Accent=Color.FromArgb(247,195,103),Muted=Color.FromArgb(173,185,193),White=Color.FromArgb(242,245,245),Mint=Color.FromArgb(113,225,182);
    readonly TextBox query=new();
    readonly ListBox results=new();
    readonly Label state=new(),ocr=new(),sample=new(),details=new(),value=new(),market=new(),best=new(),seller=new(),count=new(),hint=new();
    readonly TextBox report=new();
    readonly NumericUpDown quantity=new();
    readonly Button update=new();
    readonly CancellationTokenSource lifetime=new();
    Release? availableRelease;
    readonly Button sync=new(),key=new();
    readonly Button[] modes=[new(),new(),new()],langs=[new(),new()];
    readonly System.Windows.Forms.Timer refresh=new(){Interval=900000}, hide=new(){Interval=4500};
    readonly Popup popup=new();
    bool scanning,registered,recording;
    int mode,lang;
    Keys binding;
    Catalog? catalog;
    string Language=>lang==0?"ru-RU":"en-US";
    string Mode=>modes[mode].Text;
    string Config=>Path.Combine(Folder,"settings.txt");
    T Add<T>(T c,int x,int y,int w,int h,string text="",float size=10,bool bold=false,Color? bg=null,Color? fg=null) where T:Control {
        c.SetBounds(x,y,w,h);c.Text=text;c.BackColor=bg??Ink;c.ForeColor=fg??White;
        c.Font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular);
        if(c is Label label){label.TextAlign=ContentAlignment.MiddleLeft;label.UseMnemonic=false;}
        if(c is Button b){b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=0;b.Cursor=Cursors.Hand;b.UseMnemonic=false;}
        Controls.Add(c);c.BringToFront();return c;
    }
    void Caption(int x,int y,int w,string s,Color? bg=null)=>Add(new Label(),x,y,w,22,s,9,true,bg,Muted);
    protected override void OnPaintBackground(PaintEventArgs e){
        base.OnPaintBackground(e);
        var g=e.Graphics;
        g.TranslateTransform(AutoScrollPosition.X,AutoScrollPosition.Y);
        g.ScaleTransform(DeviceDpi/96f,DeviceDpi/96f);
        using var panel=new SolidBrush(Surface);
        using var field=new SolidBrush(Field);
        g.FillRectangle(panel,24,204,348,408);
        g.FillRectangle(panel,388,204,528,408);
        g.FillRectangle(field,40,218,316,43);
        g.ResetTransform();
    }
    public Dashboard(){
        Directory.CreateDirectory(Folder);
        Text="Tarkov++   /   Проверка цен";BackColor=Ink;ClientSize=new Size(940,656);
        FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;StartPosition=FormStartPosition.CenterScreen;
        AutoScroll=true;DoubleBuffered=true;
        var cfg=File.Exists(Config)?File.ReadAllLines(Config):[];
        int Get(int i)=>int.TryParse(cfg.ElementAtOrDefault(i),out int n)?n:0;
        mode=Math.Clamp(Get(0),0,2);lang=Math.Clamp(Get(1),0,1);
        Keys[] old=[Keys.F8,Keys.F7,Keys.F6,Keys.F9,Keys.F10,Keys.F4];
        binding=cfg.Length>=4?(Keys)Get(3):old[Math.Clamp(Get(2),0,5)];
        if((binding&Keys.KeyCode)==Keys.None)binding=Keys.F8;
        Add(new Label(),24,17,5,32,"",10,false,Accent);
        Add(new Label(),40,11,220,43,"TARKOV++",20,true,Ink,Accent);
        Add(state,258,8,498,50,"Загрузка каталога…",10,false,Ink,Muted).TextAlign=ContentAlignment.MiddleRight;
        Add(sync,774,13,142,40,"Обновить цены",10,true,Field);
        Add(new Label(),24,66,892,1,"",10,false,Field);
        Caption(24,81,275,"РЕЖИМ ИГРЫ");Caption(330,81,205,"ЯЗЫК ИГРЫ");Caption(575,81,335,"КЛАВИША ПРОВЕРКИ");
        for(int i=0;i<3;i++){
            int index=i;
            Add(modes[i],24+90*i,108,88,42,new[]{"PvP","PvE","Season"}[i],10,true);
            modes[i].Click+=async (_,_)=>{if(index==mode||!sync.Enabled)return;mode=index;Setup();await LoadMode();};
        }
        for(int i=0;i<2;i++){
            int index=i;
            Add(langs[i],330+103*i,108,101,42,index==0?"Русский":"English",10,true);
            langs[i].Click+=(_,_)=>{lang=index;Setup();Search();};
        }
        Add(key,575,108,341,42,"",11,true,Accent,Ink);
        key.Click+=(_,_)=>Record(!recording);
        key.LostFocus+=(_,_)=>{if(recording)Record(false);};
        Deactivate+=(_,_)=>{if(recording)Record(false);};
        Add(ocr,24,155,400,44,"",10,false,Ink,Mint);
        Add(new Button(),429,158,138,38,"Запасы  +",10,true,Field).Click+=(_,_)=>{
            if(catalog==null)return;using var f=Tracker();f.ShowDialog(this);};
        Add(new Button(),575,158,146,38,"Цвета и комиссия",10,true,Field).Click+=(_,_)=>Configure();
        Add(scanButton,729,158,187,38,"Скан   Ctrl+Shift+F7",10,true,Field);
        scanButton.Click+=async (_,_)=>await Inventory();
        Add(new Label(),50,218,58,43,"Поиск",10,true,Field,Muted);
        Add(query,112,228,236,26,"",11,false,Field);query.BorderStyle=BorderStyle.None;
        query.PlaceholderText="Предмет или модель";query.AccessibleName="Поиск по названию";
        Add(count,42,267,310,25,"",9,true,Surface,Muted);
        Add(results,32,297,332,305,"",10,false,Surface);
        results.DrawMode=DrawMode.OwnerDrawFixed;results.ItemHeight=50;results.DrawItem+=DrawRow;
        results.IntegralHeight=false;results.BorderStyle=BorderStyle.None;results.AccessibleName="Предметы";
        Add(hint,410,216,484,24,"",9,true,Surface,Accent);
        Add(sample,410,244,484,75,"",14,true,Surface);
        sample.AutoEllipsis=true;
        Add(new Label(),410,328,484,1,"",9,false,Field);
        Caption(410,340,222,"БАРАХОЛКА",Surface);
        Add(seller,655,340,239,22,"",9,true,Surface,Muted);
        Add(market,410,363,240,40,"",17,true,Surface);
        Add(best,655,363,239,40,"",17,true,Surface);
        Add(value,410,411,321,42,"",12,true,Field).Padding=new Padding(12,0,0,0);
        Add(new Label(),741,411,46,42,"Шт.",10,true,Surface,Muted);
        Add(quantity,786,418,108,32,"",11,true,Field);quantity.Minimum=1;quantity.Maximum=1000000;quantity.ValueChanged+=(_,_)=>Display();
        Add(report,410,461,486,140,"",10,false,Surface,White);report.Multiline=true;report.ReadOnly=true;
        report.BorderStyle=BorderStyle.None;report.ScrollBars=ScrollBars.Vertical;
        Add(new Label(),24,617,558,34,"Tarkov.dev   /   Цены за штуку   •   Комиссия оценочная   •   Обновление каждые 15 мин",9,false,Ink,Muted);
        Add(update,590,616,326,36,$"v{Release.Current}    ·    Проверить обновления",10,true,Field);
        update.Click+=async (_,_)=>await UpdateApp(false);
        AutoScaleMode=AutoScaleMode.Dpi;AutoScaleDimensions=new SizeF(96,96);
        Shown+=async (_,_)=>{
            var area=Screen.FromControl(this).WorkingArea;
            if(Height>area.Height||Width>area.Width){Size=new Size(Math.Min(Width,area.Width),Math.Min(Height,area.Height));Location=area.Location;}
            if(!Environment.GetCommandLineArgs().Contains("--ui-test"))_=UpdateApp(true);
            shortcuts.Press+=id=>{
                if(IsDisposed||recording||scanning||inventoryOpen)return;
                if(id==1)_=Check();
                else if(id==2&&Enabled)_=Inventory();
            };
            results.ItemHeight=LogicalToDeviceUnits(50);Setup();await LoadMode();refresh.Start();
            if(Environment.GetCommandLineArgs().Contains("--ui-test")){
                if(catalog==null){File.WriteAllText("ui-failure.txt",state.Text);Environment.Exit(2);}
                var oldBinding=binding;
                Message message=Message.Create(Handle,0x100,0,0);
                key.PerformClick();
                ProcessCmdKey(ref message,Keys.Control|Keys.Shift|Keys.F8);
                if(!registered||binding!=(Keys.Control|Keys.Shift|Keys.F8))Environment.Exit(3);
                key.PerformClick();ProcessCmdKey(ref message,Keys.Escape);
                if(recording||!registered||binding!=(Keys.Control|Keys.Shift|Keys.F8))Environment.Exit(4);
                key.PerformClick();ProcessCmdKey(ref message,oldBinding);
                using var bmp=new Bitmap(Width,Height);
                DrawToBitmap(bmp,new Rectangle(Point.Empty,Size));
                bmp.Save("window.png",System.Drawing.Imaging.ImageFormat.Png);
                void Snap(Form window,string file){
                    using var buffer=new Bitmap(window.Width,window.Height);
                    window.DrawToBitmap(buffer,new Rectangle(Point.Empty,window.Size));
                    buffer.Save(file+".png",System.Drawing.Imaging.ImageFormat.Png);
                }
                using(var tracker=Tracker()){
                    tracker.Show();
                    var table=tracker.Controls.OfType<DataGridView>().Single();
                    if(table.RowCount<400)throw new Exception("Tracker empty");
                    Snap(tracker,"goals");tracker.Close();
                }
                using(var input=new Bitmap(315,315)){
                    using var source=typeof(Vision).Assembly.GetManifestResourceStream("Grid.bin")!;
                    using var review=Review(input,catalog,new Vision(catalog,source),new byte[315,315],[]);
                    review.Show();Snap(review,"scan");review.Close();
                }
                var cartridge=catalog.Items.First(i=>i.Info.StartsWith("Урон")&&i.Best>0);
                popup.Present(new Point(120,100),cartridge.Ru,Card(cartridge,20,0,catalog),Accent);
                Snap(popup,"ammo");popup.Hide();
                var door=catalog.Items.First(i=>i.Info.StartsWith("Ресурс")&&Book.Doors.ContainsKey(i.Id));
                popup.Present(new Point(120,100),door.Ru,Card(door,null,0,catalog),Accent);
                Snap(popup,"key");popup.Hide();
                var pack=catalog.Items.First(i=>i.Pack>0);
                popup.Present(new Point(120,100),pack.Ru,Card(pack,null,0,catalog),Accent);
                Snap(popup,"box");popup.Hide();
                query.Text="M4A1";
                var options=catalog.Alternatives("M4A1")!;
                popup.Present(new Point(120,100),"PvP    /    3 совп.    ·    до комиссии",options.VariantText(true),Accent,true);
                using(var multi=new Bitmap(popup.Width,popup.Height)){
                    popup.DrawToBitmap(multi,new Rectangle(Point.Empty,popup.Size));
                    multi.Save("multiple.png",System.Drawing.Imaging.ImageFormat.Png);
                }
                popup.Hide();
                DrawToBitmap(bmp,new Rectangle(Point.Empty,Size));
                bmp.Save("weapon.png",System.Drawing.Imaging.ImageFormat.Png);
                WindowState=FormWindowState.Minimized;
                var before=checks;
                File.WriteAllText("ready.txt","F8");
                for(int n=0;n<200&&(checks==before||scanning||!popup.Visible);n++)await Task.Delay(100);
                if(checks==before||scanning||!popup.Visible)throw new InvalidOperationException("Global hotkey did not produce a popup");
                Snap(popup,"hotkey");
                WindowState=FormWindowState.Normal;
            }
        };
        query.TextChanged+=(_,_)=>Search(false);
        query.KeyDown+=(_,e)=>{if(e.KeyCode==Keys.Down&&results.Items.Count>0){results.Focus();e.SuppressKeyPress=true;}};
        results.SelectedIndexChanged+=(_,_)=>{quantity.Value=1;Display();};
        sync.Click+=async (_,_)=>await LoadMode(true);refresh.Tick+=async (_,_)=>await LoadMode(true);
        hide.Tick+=(_,_)=>{popup.Hide();hide.Stop();};
        FormClosed+=(_,_)=>{lifetime.Cancel();shortcuts.Dispose();refresh.Dispose();hide.Dispose();popup.Dispose();};
    }
    async Task UpdateApp(bool startup){
        if(!update.Enabled)return;
        update.Enabled=false;
        string? staged=null;
        try{
            if(availableRelease==null){
                update.Text=$"v{Release.Current}    ·    Проверяем версию…";
                availableRelease=await Release.Latest(lifetime.Token);
                if(IsDisposed)return;
                if(availableRelease==null){
                    update.Text=$"v{Release.Current}    ·    Актуально    ·    Проверить";
                    return;
                }
                update.BackColor=Accent;update.ForeColor=Ink;
                update.Text=$"v{Release.Current}    →    Обновить до {availableRelease.Version}";
                return;
            }
            update.Text="Загрузка обновления…";
            staged=await availableRelease.Download(new Progress<int>(p=>{
                if(!IsDisposed&&!update.Enabled)update.Text=$"Загрузка обновления    {p}%";
            }),lifetime.Token);
            if(IsDisposed)return;
            Release.Restart(staged);
            staged=null;
            Close();
        }catch(Exception e){
            if(IsDisposed)return;
            update.Text=availableRelease==null?$"v{Release.Current}   ·   Повторить проверку":"Повторить обновление";
            if(!startup)MessageBox.Show(this,e.Message+"\nПроверьте доступ к GitHub и права записи в папку приложения.","Обновление Tarkov++",MessageBoxButtons.OK,MessageBoxIcon.Warning);
        }finally{
            if(staged!=null)try{File.Delete(staged);}catch(IOException){}
            if(!IsDisposed)update.Enabled=true;
        }
    }
    string Title(Item i)=>lang==0?i.Ru:i.En;
    void DrawRow(object? sender,DrawItemEventArgs e){
        if(e.Index<0||e.Index>=results.Items.Count)return;
        var i=(Item)results.Items[e.Index];var r=e.Bounds;
        bool selected=e.State.HasFlag(DrawItemState.Selected);
        using var brush=new SolidBrush(selected?Field:Surface);
        e.Graphics.FillRectangle(brush,r);
        using var accent=new SolidBrush(selected?Accent:Tier(Slot(i)));
        e.Graphics.FillRectangle(accent,r.X,r.Y+4,LogicalToDeviceUnits(3),r.Height-8);
        var box=Rectangle.Inflate(r,-LogicalToDeviceUnits(12),0);
        const TextFormatFlags flags=TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter;
        box.Height=r.Height/2;
        TextRenderer.DrawText(e.Graphics,Title(i),results.Font,box,selected?Accent:White,flags);
        box.Y+=box.Height;
        TextRenderer.DrawText(e.Graphics,Price(Slot(i))+"  /  слот",count.Font,box,Muted,flags);
        e.DrawFocusRectangle();
    }
    static string Price(int n)=>n>0?Item.Money(n):"—";
    static string Combo(Keys keys){
        var k=keys&Keys.KeyCode;
        return (keys.HasFlag(Keys.Control)?"Ctrl + ":"")+(keys.HasFlag(Keys.Alt)?"Alt + ":"")+(keys.HasFlag(Keys.Shift)?"Shift + ":"")+
               (k>=Keys.D0&&k<=Keys.D9?k.ToString()[1..]:k.ToString());
    }
    void Save()=>File.WriteAllLines(Config,[mode.ToString(),lang.ToString(),"0",((int)binding).ToString()]);
    void Record(bool on){
        if(on){
            recording=true;
            if(registered)shortcuts.Remove(1);
            registered=false;key.Text="Нажмите сочетание…";
            ocr.Text="Нажмите клавишу отдельно или вместе с Ctrl, Alt, Shift.   Esc — отменить.";
        }else{recording=false;Setup();}
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys data){
        if(!recording)return base.ProcessCmdKey(ref msg,data);
        var code=data&Keys.KeyCode;
        if(code==Keys.Escape){Record(false);return true;}
        if(code is Keys.ControlKey or Keys.ShiftKey or Keys.Menu or Keys.LWin or Keys.RWin)return true;
        if(!Bind(data)){ocr.ForeColor=Accent;ocr.Text="Сочетание занято или зарезервировано Windows. Попробуйте другое или нажмите Esc.";return true;}
        binding=data;recording=false;Setup();return true;
    }
    bool Bind(Keys data){
        if(data==Hotkeys.Grid)shortcuts.Remove(2);
        return registered=shortcuts.Register(1,data);
    }
    void Setup(){
        Save();
        if(!registered)Bind(binding);
        shortcuts.Remove(2);
        scanButton.Text=binding!=Hotkeys.Grid&&shortcuts.Register(2,Hotkeys.Grid)?"Скан   Ctrl+Shift+F7":"Сканировать мышью";
        key.Text=Combo(binding)+"     ·     Изменить";
        void PaintChoice(Button[] buttons,int selected){
            for(int i=0;i<buttons.Length;i++){
                buttons[i].BackColor=i==selected?Color.FromArgb(83,66,42):Field;
                buttons[i].ForeColor=i==selected?Accent:Muted;
                buttons[i].FlatAppearance.BorderSize=i==selected?1:0;buttons[i].FlatAppearance.BorderColor=Accent;
            }
        }
        PaintChoice(modes,mode);PaintChoice(langs,lang);
        bool available;
        try{available=Scan.Available(Language);}catch{available=false;}
        ocr.ForeColor=registered&&available?Mint:Accent;
        ocr.Text=!registered?"Клавиша занята. Нажмите «Изменить» и выберите другую.":!available?
            $"Установите компонент OCR для {Language} в Windows.":
            $"Проверка цены по названию   ·   {Combo(binding)}";
        Display();
    }
    async Task LoadMode(bool force=false){
        if(!sync.Enabled)return;
        sync.Enabled=false;foreach(var b in modes)b.Enabled=false;
        var id=Catalog.Modes[mode];var file=Path.Combine(Folder,id+".v4.json");
        if(!force)prefs=Preferences.Load(PrefPath);
        try{
            if(!force){
                popup.Hide();catalog=null;Search();
                if(File.Exists(file)){
                    try{catalog=await Task.Run(()=>new Catalog(JsonSerializer.Deserialize<Item[]>(File.ReadAllBytes(file))!));}
                    catch(Exception){catalog=null;}
                    Search();
                }
            }
            if(force||catalog==null||DateTime.UtcNow-File.GetLastWriteTimeUtc(file)>TimeSpan.FromMinutes(15)){
                state.Text=Mode+"   /   Загрузка цен…";
                catalog=await Task.Run(()=>Catalog.Fetch(id,file));Search();
            }
            state.Text=$"{Mode}   /   {catalog.Items.Length} предметов   /   обновлено {File.GetLastWriteTime(file):dd.MM HH:mm}";
        }catch(Exception e){
            state.Text=catalog==null?"Нет данных. Обновите цены. "+e.Message:$"Нет обновления. обновлено {File.GetLastWriteTime(file):dd.MM HH:mm}";
        }finally{sync.Enabled=true;foreach(var b in modes)b.Enabled=true;}
    }
    void Search(bool preserve=true){
        var previous=preserve?(results.SelectedItem as Item)?.En:null;
        results.BeginUpdate();results.Items.Clear();
        if(catalog!=null){
            var rows=string.IsNullOrWhiteSpace(query.Text)?
                new[]{"Graphics card","Colt M4A1 5.56x45 assault rifle","Gas analyzer","Bolts","LEDX Skin Transilluminator","Salewa first aid kit"}
                .Select(s=>catalog.Identify(s)).OfType<Item>().Concat(catalog.Items.Take(12)).Distinct().Take(10).ToArray():
                catalog.Search(query.Text).ToArray();
            results.Items.AddRange(rows);
            if(rows.Length>0)results.SelectedIndex=Math.Max(0,Array.FindIndex(rows,i=>i.En==previous));
        }
        count.Text=catalog==null?"ЗАГРУЗКА":string.IsNullOrWhiteSpace(query.Text)?"ПРИМЕРЫ ДЛЯ ПРОВЕРКИ":$"РЕЗУЛЬТАТЫ    {results.Items.Count}";
        results.EndUpdate();Display();
    }
    void Display(){
        report.Text="";
        if(results.SelectedItem is not Item i){
            sample.Text=catalog==null?"Ожидание каталога":"Попробуйте другое название";
            value.Text=details.Text=hint.Text=seller.Text=market.Text=best.Text="";return;
        }
        sample.Text=Title(i);
        hint.Text="ПРОВЕРИТЬ НАЗВАНИЕ    /    "+Combo(binding).ToUpperInvariant();
        value.Text=Price(Slot(i))+"   /   слот     ·     "+i.Slots+" яч.";value.ForeColor=Tier(Slot(i));
        market.Text=i.Market;best.Text=Price(i.Best);seller.Text=i.Trader.ToUpperInvariant();
        report.Text=string.Join("\n",new[]{i.Sale((int)quantity.Value,prefs.Discount),prefs.Needs(i,Book),i.Extra(catalog!,Book),i.Offers,Stamp(i)}.Where(x=>x!="")).Replace("\n","\r\n");
    }
    static string Stamp(Item i)=>i.Updated?.ToLocalTime().ToString("dd.MM.yyyy HH:mm")??"нет даты";
    string Card(Item i,int? quantity,int penalty,Catalog data){
        int q=quantity??1;
        return string.Join("\n",new[]{
            $"{Mode}{(penalty>=10?"   ≈":"")}   ·   {Price(Slot(i))} / слот   ·   "+(quantity.HasValue?$"≈ {q} шт.":i.Stack>1?"цена за 1 шт.":"1 шт."),
            i.Sale(q,prefs.Discount),i.Extra(data,Book),prefs.Needs(i,Book),Stamp(i)
        }.Where(x=>x!=""));
    }
    async Task Check(){
        scanning=true;checks++;
        var p=Cursor.Position;var data=catalog;var language=Language;
        try{
            hide.Stop();hide.Interval=4500;popup.Hide();
            ocr.Text=$"Проверка {checks}   ·   {Combo(binding)}   ·   Читаю название…";
            if(data==null)throw new InvalidOperationException("Каталог ещё не загружен. Проверьте подключение и нажмите «Обновить цены».");

            await Task.Delay(45);
            var job=Task.Run(()=>Scan.Read(p,language,data));
            if(await Task.WhenAny(job,Task.Delay(350))!=job&&!IsDisposed)
                popup.Present(p,"Tarkov++   ·   "+Combo(binding),"Читаю название…",Accent,true);
            var hit=await job.WaitAsync(TimeSpan.FromSeconds(4));
            if(IsDisposed)return;
            if(data!=catalog)throw new InvalidOperationException("Каталог обновился. Повторите проверку.");
            ocr.Text=$"Проверка {checks}   ·   {Combo(binding)}   ·   {hit?.Item.Ru}";
            if(hit==null)throw new InvalidOperationException("Название не распознано. Дождитесь подсказки и повторите.");
            var i=hit.Item;
            if(hit.Variants!=null){
                popup.Present(p,$"{Mode}    /    {hit.Variants.Length} совп.    ·    до комиссии",hit.VariantText(language=="ru-RU"),Accent,true);
                hide.Interval=7500;
                return;
            }
            string text=Card(i,hit.Quantity,hit.Penalty,data);
            hide.Interval=7500;
            popup.Present(p,language=="ru-RU"?i.Ru:i.En,text,Tier(Slot(i)));
        }catch(Exception e){
            if(!IsDisposed){
                var reason=e is TimeoutException?"OCR не ответил за 4 секунды. Повторите проверку.":e.Message;
                ocr.Text=$"Проверка {checks}   ·   "+reason;
                popup.Present(p,"Tarkov++   ·   "+Combo(binding),reason,Accent,true);
            }
        }
        finally{scanning=false;if(!IsDisposed)hide.Start();}
    }
}
class Popup:Form {
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int width,int height,uint flags);
    protected override bool ShowWithoutActivation=>true;
    protected override CreateParams CreateParams{get{var cp=base.CreateParams;cp.ExStyle|=0x080800A0;return cp;}}
    readonly Label title=new(){Dock=DockStyle.Top,Height=82,Font=new Font("Segoe UI",11,FontStyle.Bold)};
    readonly Label body=new(){Dock=DockStyle.Fill,Font=new Font("Segoe UI",10),ForeColor=Color.WhiteSmoke};
    public Popup(){
        FormBorderStyle=FormBorderStyle.None;TopMost=true;ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;
        BackColor=Color.FromArgb(20,25,29);Opacity=.96;Padding=new Padding(16);Size=new Size(390,234);AutoScaleMode=AutoScaleMode.Dpi;AutoScaleDimensions=new SizeF(96,96);
        Controls.Add(body);Controls.Add(title);
    }
    public void Present(Point p,string name,string text,Color color,bool multi=false){
        title.Height=LogicalToDeviceUnits(multi?38:82);
        int width=LogicalToDeviceUnits(multi?496:470);
        int lines=TextRenderer.MeasureText(text,body.Font,new Size(width-Padding.Horizontal,1000),TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix).Height;
        ClientSize=new Size(width,Padding.Vertical+title.Height+lines+LogicalToDeviceUnits(16));
        body.UseMnemonic=title.UseMnemonic=false;
        title.Text=name;title.ForeColor=color;body.Text=text;
        var r=Screen.FromPoint(p).WorkingArea;
        Location=new Point(Math.Max(r.Left,p.X+Width+24<r.Right?p.X+24:p.X-Width-24),Math.Max(r.Top,Math.Min(p.Y+20,r.Bottom-Height)));
        if(!Visible)Show();
        SetWindowPos(Handle,new IntPtr(-1),0,0,0,0,0x0013);
        Refresh();
    }
}
