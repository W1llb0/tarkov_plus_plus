partial class Dashboard{
    Preferences prefs=new();
    string PrefPath=>Path.Combine(Folder,Catalog.Modes[mode]+".prefs.json");
    Guide Book=>Guide.All[Catalog.Modes[mode]];
    int Slot(Item i)=>i.PerSlot(prefs.Discount);
    Color Tier(int p)=>Color.FromArgb(unchecked((int)0xff000000)|prefs.Colors[prefs.Thresholds.Count(n=>p>=n)]);
    static Form Dialog(string title,int w,int h){var dialog=new Form{
        Text="Tarkov++    /    "+title,ClientSize=new(w,h),StartPosition=FormStartPosition.CenterParent,
        Font=new Font("Segoe UI",10),BackColor=Ink,ForeColor=White,MinimizeBox=false,AutoScroll=true,
        AutoScaleMode=AutoScaleMode.Dpi,AutoScaleDimensions=new(96,96)};ThemeWindow(dialog);return dialog;}
    static T Put<T>(Form f,T c,int x,int y,int w,int h,string text="") where T:Control{
        c.SetBounds(f.LogicalToDeviceUnits(x),f.LogicalToDeviceUnits(y),f.LogicalToDeviceUnits(w),f.LogicalToDeviceUnits(h));
        if(text!="")c.Text=text;
        c.ForeColor=White;c.BackColor=c is Label or CheckBox?Ink:Field;
        if(c is Label l){l.TextAlign=ContentAlignment.MiddleLeft;l.UseMnemonic=false;}
        if(c is Button b){b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=0;b.Cursor=Cursors.Hand;}
        f.Controls.Add(c);return c;
    }
    static DataGridView Table(Form f,int y,int height,params (string Name,int Width)[] columns){
        var grid=Put(f,new DataGridView(),18,y,924,height);
        grid.Anchor=AnchorStyles.Left|AnchorStyles.Right|AnchorStyles.Top|AnchorStyles.Bottom;
        grid.AllowUserToAddRows=grid.AllowUserToDeleteRows=grid.RowHeadersVisible=grid.EnableHeadersVisualStyles=false;
        grid.BackgroundColor=Surface;grid.BorderStyle=BorderStyle.None;grid.GridColor=Field;grid.CellBorderStyle=DataGridViewCellBorderStyle.SingleHorizontal;
        grid.ColumnHeadersBorderStyle=DataGridViewHeaderBorderStyle.None;
        grid.AlternatingRowsDefaultCellStyle.BackColor=Hex(0x202323);
        grid.SelectionMode=DataGridViewSelectionMode.FullRowSelect;grid.MultiSelect=false;
        grid.DefaultCellStyle=new(){BackColor=Surface,ForeColor=White,SelectionBackColor=Selected,SelectionForeColor=White,Padding=new Padding(3)};
        grid.ColumnHeadersDefaultCellStyle=new(){BackColor=Field,ForeColor=Muted,Padding=new Padding(3)};
        grid.ColumnHeadersHeight=f.LogicalToDeviceUnits(35);grid.RowTemplate.Height=f.LogicalToDeviceUnits(39);
        foreach(var (name,width) in columns){
            DataGridViewColumn col=name is "+" or "−" or "Готово" or "Выбор"?new DataGridViewButtonColumn{FlatStyle=FlatStyle.Flat}:new DataGridViewTextBoxColumn();
            col.HeaderText=name;col.Name=name;col.Width=f.LogicalToDeviceUnits(width);col.ReadOnly=true;col.SortMode=DataGridViewColumnSortMode.NotSortable;
            if(col is DataGridViewButtonColumn)col.DefaultCellStyle=new(){BackColor=Field,ForeColor=Mint,Alignment=DataGridViewContentAlignment.MiddleCenter};
            grid.Columns.Add(col);
        }
        grid.Columns[0].AutoSizeMode=DataGridViewAutoSizeColumnMode.Fill;
        grid.Columns[0].MinimumWidth=f.LogicalToDeviceUnits(150);
        return grid;
    }
    void SavePrefs(){
        try{prefs.Save(PrefPath);}catch(Exception ex){MessageBox.Show("Не удалось сохранить настройки. "+ex.Message);}
        Display();results.Invalidate();
    }
    Form Tracker(string initial=""){
        var data=catalog!;
        var f=Dialog("Запасы • "+Mode,960,680);
        Put(f,new Label(),18,9,500,40,"Мои запасы   ·   "+Mode).Font=new Font("Segoe UI Semibold",16);
        var track=Put(f,new Panel(),18,56,924,4);
        var progress=new Panel{BackColor=Mint,Height=track.Height};track.Controls.Add(progress);
        var filter=Put(f,new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,FlatStyle=FlatStyle.Flat},18,78,176,35);
        filter.Items.AddRange(["Все цели","Каппа","Убежище","Задания","Путь к Каппе"]);filter.SelectedIndex=0;
        var search=Put(f,new TextBox{PlaceholderText="Предмет, задание или модуль"},212,78,360,34,initial);
        var only=Put(f,new CheckBox(),593,75,210,34,"Только недостающее");
        var summary=Put(f,new Label(),650,12,292,36);summary.ForeColor=Mint;summary.TextAlign=ContentAlignment.MiddleRight;
        Put(f,new Label(),18,110,924,34,"+ / −  запас для конкретной цели. Число можно ввести в «Есть». K — задание для Каппы. ◆ — найти в рейде.").ForeColor=Muted;
        var grid=Table(f,148,510,("Предмет",280),("Цель",242),("Нужно",78),("−",42),("Есть",80),("+",42),("Ещё",72),("Готово",74));
        grid.Columns[4].ReadOnly=false;
        grid.Columns[0].DefaultCellStyle.Padding=new Padding(f.LogicalToDeviceUnits(46),0,3,0);
        void RefreshGrid(){if(!grid.IsDisposed&&grid.Visible)grid.InvalidateColumn(0);}
        artwork.Changed+=RefreshGrid;
        f.Disposed+=(_,_)=>artwork.Changed-=RefreshGrid;
        grid.CellPainting+=(_,e)=>{
            if(e.ColumnIndex!=0||e.RowIndex<0||grid.Rows[e.RowIndex].Cells[0].Tag is not string id)return;
            e.Paint(e.ClipBounds,DataGridViewPaintParts.All);
            var box=e.CellBounds;
            int side=f.LogicalToDeviceUnits(32);
            var dest=new Rectangle(box.Left+f.LogicalToDeviceUnits(6),box.Top+(box.Height-side)/2,side,side);
            if(artwork[id] is Bitmap photo){
                float scale=side/(float)Math.Max(photo.Width,photo.Height);
                int w=(int)(photo.Width*scale),h=(int)(photo.Height*scale);
                e.Graphics!.DrawImage(photo,dest.Left+(side-w)/2,dest.Top+(side-h)/2,w,h);
            }else{
                Glyph(e.Graphics!,"stack",dest.Left+side/2,dest.Top+side/2,Muted);
                _=artwork.Load(id);
            }
            e.Handled=true;
        };
        var rows=Book.Goals.Select(g=>(g,items:g.Ids.Select(id=>data.ById.GetValueOrDefault(id)).OfType<Item>().ToArray()))
            .Where(x=>x.items.Length>0).OrderBy(x=>x.g.Kind).ThenBy(x=>x.g.Target).ThenBy(x=>x.items[0].Ru).ToArray();
        bool loading=false;
        void Populate(){
            loading=true;grid.Rows.Clear();
            int done=0,total=0;
            var term=Catalog.Key(search.Text);
            foreach(var (g,items) in rows){
                if(filter.SelectedIndex==4?!(g.Kind=="Каппа"||g.Target.EndsWith("• K")):filter.SelectedIndex!=0&&g.Kind!=filter.Text)continue;
                if(term!=""&&!Catalog.Key(g.Target).Contains(term)&&!items.Any(i=>i.Aliases.Any(a=>a.Contains(term))))continue;
                int have=prefs.Have(g);total++;
                if(have==g.Count){done++;if(only.Checked)continue;}
                var name=string.Join(" / ",items.Select(Title));
                var row=grid.Rows[grid.Rows.Add(name,(g.Fir?"◆ ":"")+g.Target,g.Count,"−",have,"+",g.Count-have,"✓")];
                row.Tag=g;row.Cells[0].Tag=items[0].Id;row.Cells[0].ToolTipText=name;row.Cells[1].ToolTipText=g.Kind+" · "+g.Target;
                row.Cells[6].Style.ForeColor=have==g.Count?Mint:Accent;
            }
            progress.Width=track.Width*done/Math.Max(total,1);summary.Text=$"Собрано   {done} из {total}    ·    {done*100/Math.Max(total,1)}%";loading=false;
        }
        void Change(DataGridViewRow row,int n){
            var g=(Goal)row.Tag!;prefs.Set(g,n);SavePrefs();
            loading=true;
            row.Cells[4].Value=prefs.Have(g);row.Cells[6].Value=g.Count-prefs.Have(g);
            loading=false;
            if(prefs.Have(g)==g.Count||prefs.Have(g)==g.Count-1){
                int first=grid.FirstDisplayedScrollingRowIndex;
                f.BeginInvoke((Action)(()=>{if(f.IsDisposed)return;Populate();if(first>0&&grid.RowCount>first)grid.FirstDisplayedScrollingRowIndex=first;}));
            }
        }
        grid.CellContentClick+=(_,e)=>{
            if(e.RowIndex<0||e.ColumnIndex is not (3 or 5 or 7))return;
            var row=grid.Rows[e.RowIndex];var g=(Goal)row.Tag!;
            Change(row,e.ColumnIndex==7?g.Count:prefs.Have(g)+(e.ColumnIndex==5?1:-1));
        };
        grid.CellEndEdit+=(_,e)=>{
            if(loading||e.RowIndex<0)return;
            var row=grid.Rows[e.RowIndex];
            Change(row,int.TryParse(row.Cells[4].Value?.ToString(),out var n)?n:prefs.Have((Goal)row.Tag!));
        };
        filter.SelectedIndexChanged+=(_,_)=>Populate();only.CheckedChanged+=(_,_)=>Populate();search.TextChanged+=(_,_)=>Populate();
        Populate();return f;
    }
    void Configure(){
        using var f=Dialog("Цвета и комиссия • "+Mode,508,455);
        Put(f,new Label(),22,13,456,48,"Цена за ячейку после комиссии. Нажмите на цвет для замены.").ForeColor=Accent;
        var numbers=new List<NumericUpDown>();var colors=new List<Button>();
        for(int j=0;j<5;j++){
            Put(f,new Label(),22,72+j*48,155,35,j==0?"Базовый цвет":"От, ₽");
            if(j>0)numbers.Add(Put(f,new NumericUpDown{Maximum=1000000000,ThousandsSeparator=true,Value=prefs.Thresholds[j-1]},182,76+j*48,170,34));
            var btn=Put(f,new ActionButton(),374,72+j*48,105,34);
            btn.BackColor=Color.FromArgb(unchecked((int)0xff000000)|prefs.Colors[j]);colors.Add(btn);
            btn.Click+=(_,_)=>{using var d=new ColorDialog{Color=btn.BackColor,FullOpen=true};if(d.ShowDialog(f)==DialogResult.OK)btn.BackColor=d.Color;};
        }
        Put(f,new Label(),22,315,317,44,"Скидка на комиссию, %  (0 — без бонусов)");
        var discount=Put(f,new NumericUpDown{Maximum=99,Value=prefs.Discount},374,323,105,32);
        var save=Put(f,new ActionButton(),22,382,457,48,"Сохранить");save.ForeColor=Ink;save.BackColor=Accent;
        save.Click+=(_,_)=>{
            var values=numbers.Select(n=>(int)n.Value).ToArray();
            if(values[0]==0||!values.SequenceEqual(values.Distinct().Order())){MessageBox.Show("Укажите возрастающие пороги больше нуля.");return;}
            prefs.Thresholds=values;prefs.Colors=colors.Select(c=>c.BackColor.ToArgb()&0xffffff).ToArray();
            prefs.Discount=(int)discount.Value;SavePrefs();f.Close();
        };
        f.ShowDialog(this);
    }
}
