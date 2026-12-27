using System.Runtime.InteropServices;
using System.Text.Json;

static class Program {
    [STAThread] static void Main(){
        using var mutex=new Mutex(true,@"Local\TarkovPlusPrice",out bool first);
        if(!first){MessageBox.Show("Tarkov++ уже запущен. Проверьте панель задач.");return;}
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.Run(new Dashboard());
    }
}

class Dashboard:Form {
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hwnd,int id,uint mod,uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hwnd,int id);
    static readonly string Folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"TarkovPlus");
    static readonly Color Ink=Color.FromArgb(19,23,26), PanelColor=Color.FromArgb(32,38,42), Accent=Color.FromArgb(240,197,124);
    readonly ComboBox mode=new(),lang=new(),key=new();
    readonly TextBox query=new();
    readonly ListBox results=new();
    readonly Label state=new(),ocr=new(),sample=new(),details=new(),offers=new(),value=new();
    readonly Button sync=new();
    readonly System.Windows.Forms.Timer refresh=new(){Interval=900000}, hide=new(){Interval=4000};
    readonly Popup popup=new();
    bool scanning,registered;
    Catalog? catalog;
    string Language=>lang.SelectedIndex==0?"ru-RU":"en-US";
    string Mode=>mode.Text;
    string Config=>Path.Combine(Folder,"settings.txt");
    T Add<T>(T c,int x,int y,int w,int h,string text="",float size=10,bool bold=false) where T:Control {
        c.SetBounds(x,y,w,h);c.Text=text;c.BackColor=Ink;c.ForeColor=Color.WhiteSmoke;
        c.Font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular);
        Controls.Add(c);return c;
    }
    void Caption(int x,int y,string text)=>Add(new Label(),x,y,y==78?145:364,22,text,9,true).ForeColor=Accent;
    void Choice(ComboBox c,int x,int width,string[] choices,int index){
        Add(c,x,103,width,32);c.DropDownStyle=ComboBoxStyle.DropDownList;c.FlatStyle=FlatStyle.Flat;
        c.Items.AddRange(choices);c.SelectedIndex=Math.Clamp(index,0,choices.Length-1);
    }
    public Dashboard(){
        Directory.CreateDirectory(Folder);
        Text="Tarkov++   /   Price Check"; BackColor=Ink;ClientSize=new Size(780,600);
        FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;StartPosition=FormStartPosition.CenterScreen;
        AutoScaleMode=AutoScaleMode.Dpi;AutoScaleDimensions=new SizeF(96,96);
        var cfg=File.Exists(Config)?File.ReadAllLines(Config):[];
        int Get(int i)=>int.TryParse(cfg.ElementAtOrDefault(i),out int n)?n:0;
        Add(new Label(),24,16,360,45,"TARKOV++",22,true).ForeColor=Accent;
        Add(state,288,29,470,40,"Загрузка…",9).TextAlign=ContentAlignment.TopRight;
        Caption(24,78,"РЕЖИМ");Caption(206,78,"ЯЗЫК ИГРЫ");Caption(390,78,"КЛАВИША");
        Choice(mode,24,160,["PvP","PvE","Season"],Get(0));
        Choice(lang,206,162,["Русский","English"],Get(1));
        Choice(key,390,144,["F8","F7","F6","F9","F10","F4"],Get(2));
        Add(sync,556,99,198,34,"Обновить цены",10,true);sync.FlatStyle=FlatStyle.Flat;sync.BackColor=Accent;sync.ForeColor=Ink;
        Add(ocr,24,149,730,40,"",10);
        Caption(24,196,"ПОИСК   /   RU + EN");
        Add(query,24,222,320,31,"",12);query.BackColor=PanelColor;query.PlaceholderText="Название или сокращение";
        Add(results,24,261,320,282);results.BorderStyle=BorderStyle.None;results.BackColor=PanelColor;
        results.IntegralHeight=false;results.HorizontalScrollbar=true;
        Caption(368,196,"ПРОВЕРКА OCR   /   НАВЕДИ КУРСОР");
        Add(sample,368,222,386,76,"Видеокарта",13,true).TextAlign=ContentAlignment.MiddleCenter;
        sample.BackColor=Color.FromArgb(8,10,12);
        Add(value,368,312,388,36,"",15,true);
        Add(details,368,358,388,100);
        Add(offers,368,459,388,93,"",9).ForeColor=Color.Silver;
        Add(new Label(),24,564,740,26,"Tarkov.dev   /   Цены за 1 шт. до комиссии. За слот — лучшая цена продажи. Данные могут запаздывать.",9).ForeColor=Color.Silver;
        Shown+=async (_,_)=>{Setup();await LoadMode();refresh.Start();};
        mode.SelectedIndexChanged+=async (_,_)=>{Save();await LoadMode();};
        key.SelectedIndexChanged+=(_,_)=>Setup();lang.SelectedIndexChanged+=(_,_)=>Setup();
        query.TextChanged+=(_,_)=>Search();results.SelectedIndexChanged+=(_,_)=>Display();
        sync.Click+=async (_,_)=>await LoadMode(true);refresh.Tick+=async (_,_)=>await LoadMode(true);
        hide.Tick+=(_,_)=>{popup.Hide();hide.Stop();};
        FormClosed+=(_,_)=>{UnregisterHotKey(Handle,1);refresh.Dispose();hide.Dispose();popup.Dispose();};
    }
    void Save()=>File.WriteAllLines(Config,[mode.SelectedIndex.ToString(),lang.SelectedIndex.ToString(),key.SelectedIndex.ToString()]);
    void Setup(){
        Save();UnregisterHotKey(Handle,1);
        registered=RegisterHotKey(Handle,1,0x4000,(uint)Enum.Parse<Keys>(key.Text));
        bool available;
        try{available=Scan.Available(Language);}catch{available=false;}
        ocr.Text=!registered?"Клавиша занята. Выберите другую.":!available?
            $"Нет OCR для {Language}. Установите распознавание текста в параметрах языка Windows.":
            $"Дождитесь подсказки с названием и нажмите {key.Text}. Окно можно свернуть.";
        Display();
    }
    async Task LoadMode(bool force=false){
        if(!sync.Enabled)return;
        sync.Enabled=mode.Enabled=false;
        var id=Catalog.Modes[mode.SelectedIndex];var file=Path.Combine(Folder,id+".json");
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
            state.Text=$"{Mode}   /   {catalog.Items.Length} предметов   /   Кеш {File.GetLastWriteTime(file):dd.MM HH:mm}";
        }catch(Exception e){
            state.Text=catalog==null?"Нет данных. Обновите цены. "+e.Message:$"Нет обновления. Кеш {File.GetLastWriteTime(file):dd.MM HH:mm}";
        }finally{sync.Enabled=mode.Enabled=true;}
    }
    void Search(){
        results.BeginUpdate();results.Items.Clear();
        if(catalog!=null){
            var rows=catalog.Search(query.Text.Length==0?"Видеокарта":query.Text).ToArray();
            results.Items.AddRange(rows);
            if(rows.Length>0)results.SelectedIndex=0;
        }
        results.EndUpdate();Display();
    }
    void Display(){
        if(results.SelectedItem is not Item i){sample.Text=catalog==null?"Нет каталога":"Не найдено";value.Text=details.Text=offers.Text="";return;}
        sample.Text=lang.SelectedIndex==0?i.Ru:i.En;
        value.Text=Item.Money(i.Slot)+" / слот";value.ForeColor=Tier(i.Slot);
        details.Text=$"Барахолка     {i.Market}\n{i.Trader}     {(i.Best>0?Item.Money(i.Best):"—")}\nЯчеек     {i.Slots}\nДанные     {Stamp(i)}";
        offers.Text=i.Offers;
    }
    static string Stamp(Item i)=>i.Updated?.ToLocalTime().ToString("dd.MM.yyyy HH:mm")??"нет даты";
    static Color Tier(int p)=>p switch{>=100000=>Accent,>=50000=>Color.Plum,>=25000=>Color.LightSkyBlue,>=10000=>Color.LightGreen,_=>Color.WhiteSmoke};
    protected override void WndProc(ref Message m){
        if(m.Msg==0x312&&m.WParam==1&&!scanning)_=Check();
        base.WndProc(ref m);
    }
    async Task Check(){
        scanning=true;hide.Stop();popup.Hide();
        var p=Cursor.Position;var data=catalog;var language=Language;
        try{
            if(data==null)throw new InvalidOperationException("Сначала загрузите цены.");
            await Task.Delay(45);
            var i=await Scan.Read(p,language,data);
            if(IsDisposed||data!=catalog)return;
            if(i==null)throw new InvalidOperationException("Название не распознано. Дождитесь подсказки и повторите.");
            popup.Present(p,language=="ru-RU"?i.Ru:i.En,
                $"{Mode}    •    {Item.Money(i.Slot)} / слот\nБарахолка     {i.Market}\n{i.Trader}     {(i.Best>0?Item.Money(i.Best):"—")}\n{Stamp(i)}   ·   до комиссии",Tier(i.Slot));
        }catch(Exception e){if(!IsDisposed)popup.Present(p,"Tarkov++",e.Message,Accent);}
        finally{scanning=false;if(!IsDisposed)hide.Start();}
    }
}
class Popup:Form {
    protected override bool ShowWithoutActivation=>true;
    protected override CreateParams CreateParams{get{var cp=base.CreateParams;cp.ExStyle|=0x080800A0;return cp;}}
    readonly Label title=new(){Dock=DockStyle.Top,Height=62,Font=new Font("Segoe UI",11,FontStyle.Bold)};
    readonly Label body=new(){Dock=DockStyle.Fill,Font=new Font("Segoe UI",10),ForeColor=Color.WhiteSmoke};
    public Popup(){
        FormBorderStyle=FormBorderStyle.None;TopMost=true;ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;
        BackColor=Color.FromArgb(20,25,29);Opacity=.96;Padding=new Padding(16);Size=new Size(356,215);AutoScaleMode=AutoScaleMode.Dpi;AutoScaleDimensions=new SizeF(96,96);
        Controls.Add(body);Controls.Add(title);
    }
    public void Present(Point p,string name,string text,Color color){
        title.Text=name;title.ForeColor=color;body.Text=text;
        var r=Screen.FromPoint(p).WorkingArea;
        Location=new Point(Math.Max(r.Left,p.X+Width+24<r.Right?p.X+24:p.X-Width-24),Math.Max(r.Top,Math.Min(p.Y+20,r.Bottom-Height)));
        Show();
    }
}
