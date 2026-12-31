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
    readonly ActionButton scanButton=new(){Symbol="scan"};
    readonly ActionButton atlasButton=new();
    AtlasWindow? atlas;
    void ToggleAtlas(){
        if(atlas?.Visible==true){atlas.Hide();return;}
        atlas??=new AtlasWindow();
        atlas.PriceKey=binding;atlas.SetMode(mode);
        atlas.Show();
    }
    int checks;
    static readonly string Folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"TarkovPlus");
    readonly TextBox query=new();
    readonly ListPane results=new();
    readonly Label state=new(),ocr=new(),sample=new(),details=new(),value=new(),market=new(),best=new(),seller=new(),count=new(),hint=new();

    readonly QuantityField quantity=new();
    readonly ActionButton update=new();
    readonly CancellationTokenSource lifetime=new();
    Release? availableRelease;
    readonly ActionButton sync=new(){Symbol="sync"},key=new();
    readonly ActionButton[] modes=[new(),new(),new()],langs=[new(),new()];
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
    public Dashboard(){
        Directory.CreateDirectory(Folder);
        Text="Tarkov++   /   Проверка цен";BackColor=Ink;ClientSize=new Size(1000,672);
        FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;StartPosition=FormStartPosition.CenterScreen;
        AutoScroll=true;DoubleBuffered=true;
        var cfg=File.Exists(Config)?File.ReadAllLines(Config):[];
        int Get(int i)=>int.TryParse(cfg.ElementAtOrDefault(i),out int n)?n:0;
        mode=Math.Clamp(Get(0),0,2);lang=Math.Clamp(Get(1),0,1);
        Keys[] old=[Keys.F8,Keys.F7,Keys.F6,Keys.F9,Keys.F10,Keys.F4];
        binding=cfg.Length>=4?(Keys)Get(3):old[Math.Clamp(Get(2),0,5)];
        if((binding&Keys.KeyCode)==Keys.None)binding=Keys.F8;
        LayoutMain();
        AutoScaleMode=AutoScaleMode.Dpi;AutoScaleDimensions=new SizeF(96,96);
        Shown+=async (_,_)=>{
            var area=Screen.FromControl(this).WorkingArea;
            if(Height>area.Height||Width>area.Width){Size=new Size(Math.Min(Width,area.Width),Math.Min(Height,area.Height));Location=area.Location;}
            if(!Environment.GetCommandLineArgs().Contains("--ui-test"))_=UpdateApp(true);
            shortcuts.Press+=id=>{
                if(IsDisposed||recording||scanning||inventoryOpen)return;
                if(id==4){if(atlas?.Visible!=true)ToggleAtlas();atlas!.ToggleHud();}
                else if(id==3)ToggleAtlas();
                else if(id==1)_=Check();
                else if(id==2&&Enabled)_=Inventory();
            };
            notes.ItemHeight=LogicalToDeviceUnits(40);results.ItemHeight=LogicalToDeviceUnits(Row);Setup();await LoadMode();refresh.Start();
            if(Environment.GetCommandLineArgs().Contains("--ui-test")){
                if(catalog==null){File.WriteAllText("ui-failure.txt",state.Text);Environment.Exit(2);}
                query.Text="zzzzxxxxzzzznonexistent";
                if(!empty.Visible||results.Items.Count!=0)throw new Exception("Search empty state");
                query.Clear();
                var oldBinding=binding;
                Message message=Message.Create(Handle,0x100,0,0);
                key.PerformClick();
                ProcessCmdKey(ref message,Keys.Control|Keys.Shift|Keys.F8);
                if(!registered||binding!=(Keys.Control|Keys.Shift|Keys.F8))Environment.Exit(3);
                key.PerformClick();ProcessCmdKey(ref message,Keys.Escape);
                if(recording||!registered||binding!=(Keys.Control|Keys.Shift|Keys.F8))Environment.Exit(4);
                key.PerformClick();ProcessCmdKey(ref message,oldBinding);
                await Task.WhenAll(results.Items.Cast<Item>().Take(6).Select(i=>artwork.Load(i.Id)));
                File.WriteAllText("thumbs.txt",results.Items.Cast<Item>().Count(i=>artwork[i.Id]!=null).ToString());
                using var bmp=new Bitmap(Width,Height);
                DrawToBitmap(bmp,new Rectangle(Point.Empty,Size));
                bmp.Save("window.png",System.Drawing.Imaging.ImageFormat.Png);
                void Snap(Form window,string file){
                    using var buffer=new Bitmap(window.Width,window.Height);
                    window.DrawToBitmap(buffer,new Rectangle(Point.Empty,window.Size));
                    buffer.Save(file+".png",System.Drawing.Imaging.ImageFormat.Png);
                }
                ToggleAtlas();atlas!.Verify();await atlas.VerifyShots();atlas.VerifySearch();Snap(atlas,"search");atlas.VerifyGoal();Snap(atlas,"atlas");atlas.VerifyHud(Snap);await atlas.VerifyFloors(Snap);ToggleAtlas();
                var firstItem=(Item)results.SelectedItem!;
                var wasSaved=prefs.Favorites.Contains(firstItem.Id);
                if(!wasSaved)favorite.PerformClick();
                stars.PerformClick();
                if(!onlyStars||!results.Items.Contains(firstItem))throw new Exception("Favorites filter failed");
                plus.PerformClick();
                if(quantity.Value!=2)throw new Exception("Quantity step failed");
                minus.PerformClick();
                Snap(this,"favorites");
                stars.PerformClick();
                if(!wasSaved)favorite.PerformClick();
                using(var tracker=Tracker()){
                    tracker.Show();
                    var table=tracker.Controls.OfType<DataGridView>().Single();
                    if(table.RowCount<400)throw new Exception("Tracker empty");
                    await Task.WhenAll(table.Rows.Cast<DataGridViewRow>().Take(8).Select(r=>artwork.Load((string)r.Cells[0].Tag!)));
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
                await Task.WhenAll(results.Items.Cast<Item>().Take(6).Select(i=>artwork.Load(i.Id)));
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
        results.SelectedIndexChanged+=(_,_)=>{resetTab=true;quantity.Value=1;Display();};
        sync.Click+=async (_,_)=>await LoadMode(true);refresh.Tick+=async (_,_)=>await LoadMode(true);
        hide.Tick+=(_,_)=>{popup.Hide();hide.Stop();};
        FormClosed+=(_,_)=>{lifetime.Cancel();atlas?.Dispose();shortcuts.Dispose();refresh.Dispose();hide.Dispose();popup.Dispose();};
    }
    async Task UpdateApp(bool startup){
        if(!update.Enabled)return;
        update.Enabled=false;
        string? staged=null;
        string phase="Проверка версии";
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
            phase="Загрузка файла";
            update.Text="Загрузка обновления…";
            staged=await availableRelease.Download(new Progress<int>(p=>{
                if(!IsDisposed&&!update.Enabled)update.Text=$"Загрузка обновления    {p}%";
            }),lifetime.Token);
            if(IsDisposed)return;
            phase="Замена и запуск EXE";
            update.Text="Установка…";
            Release.Restart(staged);
            staged=null;
            Close();
        }catch(Exception e){
            if(IsDisposed)return;
            update.Text=availableRelease==null?$"v{Release.Current}   ·   Повторить проверку":"Повторить обновление";
            if(!startup){
                string hint=e switch{
                    UnauthorizedAccessException=>"Перенесите EXE в личную папку, например «Загрузки», и запустите оттуда.",
                    OperationCanceledException=>"Истекло время ожидания. Повторите загрузку.",
                    HttpRequestException=>"Не удалось получить файл с GitHub.",
                    InvalidDataException=>"Файл не прошёл проверку. Установка отменена.",
                    IOException=>"Проверьте свободное место и доступность файла в папке приложения.",
                    _=>"Не удалось завершить операцию."
                };
                var msg=phase+"\n"+hint+"\n\n"+e.Message;
                if(availableRelease==null)MessageBox.Show(this,msg,"Обновление Tarkov++");
                else if(MessageBox.Show(this,msg+"\n\nОткрыть прямую ссылку на EXE в браузере?",
                    "Обновление Tarkov++",MessageBoxButtons.YesNo,MessageBoxIcon.Warning)==DialogResult.Yes){
                    try{System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(availableRelease.Url){UseShellExecute=true});}
                    catch(Exception ex){MessageBox.Show(this,ex.Message+"\n"+availableRelease.Url);}
                }
            }
        }finally{
            if(staged!=null)try{File.Delete(staged);}catch(IOException){}
            if(!IsDisposed)update.Enabled=true;
        }
    }
    string Title(Item i)=>lang==0?i.Ru:i.En;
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
            registered=false;key.Text="Нажмите клавиши";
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
        if(data==Hotkeys.Hud)shortcuts.Remove(4);
        if(data==Hotkeys.Atlas)shortcuts.Remove(3);
        if(data==Hotkeys.Grid)shortcuts.Remove(2);
        return registered=shortcuts.Register(1,data);
    }
    void Setup(){
        if(atlas!=null){atlas.PriceKey=binding;atlas.SetMode(mode);}
        Save();
        if(!registered)Bind(binding);
        shortcuts.Remove(2);
        shortcuts.Remove(3);
        shortcuts.Remove(4);
        if(binding!=Hotkeys.Hud)shortcuts.Register(4,Hotkeys.Hud);
        bool hasMapKey=binding!=Hotkeys.Atlas&&shortcuts.Register(3,Hotkeys.Atlas);
        atlasButton.Text=hasMapKey?"Карта · Ctrl Shift M":"Открыть карту";
        tips.SetToolTip(atlasButton,hasMapKey?"Открыть и скрыть карту · Ctrl + Shift + M":"Ctrl + Shift + M занято. Карта доступна по кнопке.");
        bool gridKey=binding!=Hotkeys.Grid&&shortcuts.Register(2,Hotkeys.Grid);
        scanButton.Text="Сканировать";
        tips.SetToolTip(scanButton,gridKey?"Выделить сетку инвентаря   ·   Ctrl + Shift + F7":"Выделить сетку инвентаря");
        key.Text=Combo(binding).Length>8?Combo(binding):"Клавиша    "+Combo(binding);
        void PaintChoice(Button[] buttons,int selected){
            for(int i=0;i<buttons.Length;i++){
                buttons[i].BackColor=i==selected?White:Field;
                buttons[i].ForeColor=i==selected?Ink:Muted;
                ((ActionButton)buttons[i]).Active=i==selected;buttons[i].Invalidate();
            }
        }
        PaintChoice(modes,mode);PaintChoice(langs,lang);
        bool available;
        try{available=Scan.Available(Language);}catch{available=false;}
        ocr.ForeColor=registered&&available?Mint:Accent;
        ocr.Text=!registered?"Клавиша занята. Выберите другую клавишу.":!available?
            $"Установите компонент OCR для {Language} в Windows.":
            $"Проверка цены   ·   {Combo(binding)}     /     Инвентарь   ·   {(gridKey?"Ctrl + Shift + F7":"кнопка сканирования")}";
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
            state.Text=$"{Mode}   /   {catalog.Items.Length} предметов   /   обновлено в {File.GetLastWriteTime(file):HH:mm}";
        }catch(Exception e){
            state.Text=catalog==null?"Нет данных. Обновите цены. "+e.Message:$"Нет связи. Цены на {File.GetLastWriteTime(file):HH:mm}";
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
            if(onlyStars){
                var term=Catalog.Key(query.Text);
                rows=catalog.Items.Where(i=>prefs.Favorites.Contains(i.Id)&&(term.Length==0||i.Aliases.Any(a=>a.Contains(term))))
                    .OrderBy(Title).ToArray();
            }
            results.Items.AddRange(rows);
            if(rows.Length>0)results.SelectedIndex=Math.Max(0,Array.FindIndex(rows,i=>i.En==previous));
        }
        count.Text=catalog==null?"Загрузка":onlyStars?$"Избранное   {results.Items.Count}":string.IsNullOrWhiteSpace(query.Text)?"Подборка":$"Найдено    {results.Items.Count}";
        results.EndUpdate();Display();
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
    readonly Font heading=new("Segoe UI",12,FontStyle.Bold),strong=new("Segoe UI Semibold",11);
    readonly List<(string text,Font font,Color color,Rectangle bounds)> lines=[];
    const TextFormatFlags flags=TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding;
    Color accent;
    public Popup(){
        FormBorderStyle=FormBorderStyle.None;TopMost=true;ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;
        BackColor=Dashboard.Ink;Opacity=.97;DoubleBuffered=true;Font=new Font("Segoe UI",10);
    }
    protected override void Dispose(bool disposing){
        if(disposing){heading.Dispose();strong.Dispose();}
        base.Dispose(disposing);
    }
    protected override void OnPaint(PaintEventArgs e){
        using var brush=new SolidBrush(accent);
        e.Graphics.FillRectangle(brush,0,0,LogicalToDeviceUnits(4),Height);
        foreach(var line in lines)TextRenderer.DrawText(e.Graphics,line.text,line.font,line.bounds,line.color,flags);
    }
    public void Present(Point p,string name,string text,Color color,bool multi=false){
        var r=Screen.FromPoint(p).WorkingArea;
        int U(int n)=>LogicalToDeviceUnits(n);
        int width=Math.Min(r.Width,U(multi?496:470)),y=U(14);
        lines.Clear();accent=color;
        void Add(string t,Font font,Color fg,int gap){
            int w=width-U(40);
            int h=TextRenderer.MeasureText(t,font,new Size(w,int.MaxValue),flags).Height;
            lines.Add((t,font,fg,new Rectangle(U(21),y,w,h)));y+=h+U(gap);
        }
        Add(name,heading,color,6);
        var rows=text.Split('\n',StringSplitOptions.RemoveEmptyEntries);
        for(int i=0;i<rows.Length;i++){
            bool price=!multi&&rows[i].StartsWith("✓");
            var fg=multi?Dashboard.White:i==0||i==rows.Length-1?Dashboard.Muted:price?Dashboard.Mint:Dashboard.White;
            Add(rows[i],price?strong:Font,fg,!multi&&i==0?9:4);
        }
        ClientSize=new Size(width,y+U(10));
        Location=new Point(Math.Max(r.Left,p.X+Width+24<r.Right?p.X+24:p.X-Width-24),Math.Max(r.Top,Math.Min(p.Y+20,r.Bottom-Height)));
        if(!Visible)Show();
        SetWindowPos(Handle,new IntPtr(-1),0,0,0,0,0x0013);
        Refresh();
    }
}
