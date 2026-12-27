using System.Drawing.Drawing2D;

partial class Dashboard{
    readonly Artwork artwork=new();
    readonly ToolTip tips=new(){InitialDelay=380,AutoPopDelay=10000};
    readonly ActionButton clear=new(){Symbol="cross",Canvas=Field},stock=new(){Symbol="stack"},settings=new(){Symbol="tune"};
    readonly ActionButton[] tabs=[new(),new(),new()];
    readonly ActionButton go=new(){Canvas=Surface};
    readonly Label caption=new(),profit=new(),difference=new(),fee=new(),unit=new(),empty=new(),subtitle=new(),qtyLabel=new();
    readonly PictureBox hero=new(){SizeMode=PictureBoxSizeMode.Zoom};
    readonly ListPane notes=new();
    readonly Label extra=new();
    readonly Font priceFont=new("Segoe UI",10,FontStyle.Bold),secondaryFont=new("Segoe UI",9),goalFont=new("Segoe UI",10);
    int tab;
    const int Row=66;
    bool resetTab;
    void LayoutMain(){
        ThemeWindow(this);
        Add(new Label(),56,12,130,42,"TARKOV",16,true);
        Add(new Label(),184,18,1,30,"",9,false,Edge);
        for(int i=0;i<3;i++){
            int index=i;
            int x=new[]{200,263,326}[i];
            Add(modes[i],x,14,i==2?88:61,38,new[]{"PvP","PvE","Season"}[i],10,true);
            modes[i].Click+=async (_,_)=>{if(index==mode||!sync.Enabled)return;mode=index;Setup();await LoadMode();};
        }
        for(int i=0;i<2;i++){
            int index=i;
            Add(langs[i],435+i*50,14,48,38,i==0?"RU":"EN",9,true);
            tips.SetToolTip(langs[i],i==0?"Язык игры и OCR — русский":"Язык игры и OCR — английский");
            langs[i].Click+=(_,_)=>{lang=index;Setup();Search();};
        }
        Add(key,553,13,141,40,"",10,true,Field);
        tips.SetToolTip(key,"Задать клавишу проверки цены. Esc отменяет запись.");
        key.Click+=(_,_)=>Record(!recording);
        key.LostFocus+=(_,_)=>{if(recording)Record(false);};
        Deactivate+=(_,_)=>{if(recording)Record(false);};
        Add(stock,705,13,116,40,"Запасы",10,true,Field).Click+=(_,_)=>OpenGoals(false);
        Add(scanButton,831,13,159,40,"Сканировать",10,true,Accent,Ink);
        scanButton.Click+=async (_,_)=>await Inventory();
        Add(query,69,97,229,28,"",11,false,Field);query.BorderStyle=BorderStyle.None;
        query.PlaceholderText="Предмет или модель";query.AccessibleName="Поиск по названию";
        Add(clear,300,90,34,34,"",10,false,Field,Muted).Click+=(_,_)=>{query.Clear();query.Focus();};
        clear.AccessibleName="Очистить поиск";clear.Visible=false;
        Add(count,32,140,194,25,"",9,true,Surface,Muted);
        Add(new Label(),226,140,111,25,"За ячейку",9,false,Surface,Muted).TextAlign=ContentAlignment.MiddleRight;
        Add(results,20,173,328,Row*6,"",10,false,Surface);
        results.DrawMode=DrawMode.OwnerDrawFixed;results.ItemHeight=Row;results.DrawItem+=DrawRow;
        results.IntegralHeight=false;results.BorderStyle=BorderStyle.None;results.AccessibleName="Предметы";
        Add(empty,36,237,296,100,"",11,false,Surface,Muted).TextAlign=ContentAlignment.MiddleCenter;
        Add(hero,396,90,148,100,"",10,false,Hex(0x101214));hero.TabStop=false;
        Add(sample,564,85,404,72,"",15,true,Surface);sample.AutoEllipsis=true;
        Add(subtitle,565,159,405,31,"",10,false,Surface,Muted);subtitle.AutoEllipsis=true;
        Add(caption,398,210,238,23,"Барахолка",10,false,Surface,Muted);
        Add(seller,688,210,278,23,"",10,false,Surface,Muted);
        Add(market,396,235,273,38,"",17,true,Surface);
        Add(best,686,235,279,38,"",17,true,Surface);
        Add(fee,398,275,265,24,"",9,false,Surface,Muted);
        Add(unit,688,275,278,24,"",9,false,Surface,Muted);
        Add(profit,412,318,375,32,"",13,true,Gain,Mint);
        Add(difference,412,351,388,23,"",9,false,Gain,White);
        Add(qtyLabel,810,315,132,21,"Количество",9,false,Gain,Muted).TextAlign=ContentAlignment.MiddleCenter;
        Add(quantity,823,341,110,30,"",11,true,Field);
        quantity.Minimum=1;quantity.Maximum=1000000;quantity.ValueChanged+=(_,_)=>Display();quantity.TextAlign=HorizontalAlignment.Center;quantity.BorderStyle=BorderStyle.FixedSingle;
        for(int i=0;i<3;i++){
            int index=i;
            tabs[i].Canvas=Surface;
            Add(tabs[i],393+124*i,400,121,37,new[]{"Цели","Торговцы","Сведения"}[i],10,true,Surface);
            tabs[i].Click+=(_,_)=>{tab=index;Display();};
        }
        Add(go,811,400,157,37,"Мои запасы  →",10,true,Surface,Accent).Click+=(_,_)=>OpenGoals(true);
        Add(notes,397,449,570,120,"",10,false,Surface);notes.BorderStyle=BorderStyle.None;notes.IntegralHeight=false;
        notes.DrawMode=DrawMode.OwnerDrawFixed;notes.ItemHeight=40;notes.DrawItem+=DrawNote;
        notes.DoubleClick+=(_,_)=>{if(tab==0)OpenGoals(true);};
        Add(extra,398,451,568,118,"",10,false,Surface,Muted);extra.TextAlign=ContentAlignment.TopLeft;
        extra.AutoEllipsis=true;
        Add(ocr,12,585,480,35,"",10,false,Ink,Mint);ocr.AutoEllipsis=true;
        Add(state,492,585,450,35,"Загрузка каталога…",9,false,Ink,Muted).TextAlign=ContentAlignment.MiddleRight;
        Add(sync,949,585,39,35,"",9,false,Ink,Muted);sync.AccessibleName="Обновить цены";tips.SetToolTip(sync,"Запросить новые цены Tarkov.dev");
        Add(settings,9,626,189,39,"Цвета и комиссия",10,true,Ink,Muted).Click+=(_,_)=>Configure();
        Add(hint,209,625,455,40,"",9,false,Ink,Muted);
        Add(update,671,625,319,40,$"v{Release.Current}    ·    Проверить обновления",10,true,Field);
        update.Click+=async (_,_)=>await UpdateApp(false);
        artwork.Changed=()=>{if(!IsDisposed){results.Invalidate();if(results.SelectedItem is Item item){hero.Image=artwork[item.Id];if(hero.Image==null)_=artwork.Load(item.Id);}}};
        hero.Click+=(_,_)=>{if(results.SelectedItem is Item item)_=artwork.Load(item.Id);};
        FormClosed+=(_,_)=>{artwork.Dispose();tips.Dispose();priceFont.Dispose();secondaryFont.Dispose();goalFont.Dispose();};
        KeyPreview=true;
        KeyDown+=(_,e)=>{
            if(recording)return;
            if(e.Control&&e.KeyCode==Keys.F){query.Focus();query.SelectAll();e.SuppressKeyPress=true;}
            if(e.KeyCode==Keys.Escape&&query.Text!=""){query.Clear();query.Focus();e.SuppressKeyPress=true;}
        };
        query.Enter+=(_,_)=>Invalidate();query.Leave+=(_,_)=>Invalidate();
        tips.SetToolTip(query,"Ctrl + F — поиск    ·    Esc — очистить");
    }
    void OpenGoals(bool filter){
        if(catalog==null)return;
        using var f=Tracker(filter&&results.SelectedItem is Item i?Title(i):"");
        f.ShowDialog(this);
    }
    protected override void OnPaintBackground(PaintEventArgs e){
        base.OnPaintBackground(e);
        var g=e.Graphics;var state=g.Save();
        g.TranslateTransform(AutoScrollPosition.X,AutoScrollPosition.Y);
        g.ScaleTransform(DeviceDpi/96f,DeviceDpi/96f);g.SmoothingMode=SmoothingMode.AntiAlias;
        Glyph(g,"logo",31,33,Accent);
        using var line=new Pen(Edge);
        g.DrawLine(line,10,61,990,61);g.DrawLine(line,10,622,990,622);
        Box(g,new(10,70,348,514),Surface,13,Edge);Box(g,new(374,70,616,514),Surface,13,Edge);
        Box(g,new(26,85,315,44),Field,9,query.Focused?Accent:Edge);
        Glyph(g,"find",48,107,Muted);
        if(results.SelectedItem==null){g.Restore(state);return;}
        g.DrawLine(line,396,201,968,201);g.DrawLine(line,671,216,671,293);
        Box(g,new(396,310,572,73),Gain,10);
        g.DrawLine(line,396,441,968,441);g.Restore(state);
    }
    void DrawRow(object? sender,DrawItemEventArgs e){
        if(e.Index<0||e.Index>=results.Items.Count)return;
        var item=(Item)results.Items[e.Index];var r=e.Bounds;
        int U(int n)=>LogicalToDeviceUnits(n);
        bool active=e.State.HasFlag(DrawItemState.Selected);
        var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;using var fill=new SolidBrush(Surface);g.FillRectangle(fill,r);
        if(active)Box(g,Rectangle.Inflate(r,-2,-2),Selected,U(9),Accent);
        var thumb=new Rectangle(r.Left+U(11),r.Top+U(11),U(48),U(44));
        if(artwork[item.Id] is Bitmap photo){
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            float fit=Math.Min(thumb.Width/(float)photo.Width,thumb.Height/(float)photo.Height);
            int w=(int)(photo.Width*fit),h=(int)(photo.Height*fit);
            g.DrawImage(photo,thumb.X+(thumb.Width-w)/2,thumb.Y+(thumb.Height-h)/2,w,h);
        }else{
            _=artwork.Load(item.Id);
            Box(g,thumb,Field,U(6));Glyph(g,"stack",thumb.X+thumb.Width/2,thumb.Y+thumb.Height/2,Muted);
        }
        const TextFormatFlags flags=TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter;
        var box=new Rectangle(r.Left+U(68),r.Y+U(5),r.Width-U(80),U(29));
        TextRenderer.DrawText(g,Title(item),results.Font,box,active?Accent:White,flags);
        box.Y+=U(26);box.Height=U(23);
        TextRenderer.DrawText(g,$"{item.Width} × {item.Height} яч.",secondaryFont,box,Muted,flags);
        TextRenderer.DrawText(g,Price(Slot(item)),priceFont,box,Tier(Slot(item)),flags|TextFormatFlags.Right);
        if(e.State.HasFlag(DrawItemState.Focus)&&results.Focused)e.DrawFocusRectangle();
    }
    record Line(string Name,string Status,Color Tint);
    void DrawNote(object? sender,DrawItemEventArgs e){
        if(e.Index<0||e.Index>=notes.Items.Count)return;
        var n=(Line)notes.Items[e.Index];var r=e.Bounds;var g=e.Graphics;
        using var fill=new SolidBrush(e.State.HasFlag(DrawItemState.Selected)?Field:Surface);
        g.FillRectangle(fill,r);
        const TextFormatFlags flags=TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.VerticalCenter;
        var width=TextRenderer.MeasureText(n.Status,priceFont).Width+8;
        TextRenderer.DrawText(g,n.Name,goalFont,new Rectangle(r.X,r.Y,Math.Max(1,r.Width-width),r.Height),White,flags);
        TextRenderer.DrawText(g,n.Status,priceFont,r,n.Tint,flags|TextFormatFlags.Right);
        using var border=new Pen(Edge);g.DrawLine(border,r.Left,r.Bottom-1,r.Right,r.Bottom-1);
    }
    void Display(){
        clear.Visible=query.Text.Length>0;
        empty.Visible=results.Items.Count==0;results.Visible=!empty.Visible;empty.Text=catalog==null?"Загрузка предметов…":"Ничего не найдено\nПопробуйте часть названия";
        stock.Enabled=scanButton.Enabled=catalog!=null;
        notes.Items.Clear();extra.Visible=notes.Visible=go.Visible=false;
        bool show=results.SelectedItem is Item&&catalog!=null;
        quantity.Visible=qtyLabel.Visible=caption.Visible=hero.Visible=show;
        foreach(var button in tabs)button.Visible=show;
        Invalidate();
        if(results.SelectedItem is not Item i||catalog==null){
            sample.Text=catalog==null?"Ожидание каталога":"Выберите предмет";hero.Image=null;
            subtitle.Text=fee.Text=unit.Text=profit.Text=difference.Text=hint.Text=seller.Text=market.Text=best.Text="";
            return;
        }
        hero.Image=artwork[i.Id];_=artwork.Load(i.Id);
        sample.Text=Title(i);tips.SetToolTip(sample,Title(i));
        subtitle.Text=$"{i.Width} × {i.Height} яч.     /     {Price(Slot(i))} за ячейку";
        subtitle.ForeColor=Tier(Slot(i));
        hint.Text="Ctrl + F   Поиск     ·     Esc   Очистить     ·     Цены за 1 шт.";
        market.Text=i.Market;best.Text=Price(i.Best);seller.Text="Торговец   /   "+i.Trader;
        int q=(int)quantity.Value;
        var net=i.Net(q,prefs.Discount);var dealer=(long)i.Best*q;
        var total=Math.Max(net,dealer);
        fee.Text=i.Flea>0?"Комиссия ≈ "+Item.Money(i.Fee(1,prefs.Discount)):"Нет доступных предложений";
        unit.Text="Без комиссии";
        profit.Text=total>0?(net>dealer?"Барахолка":i.Trader)+"   ·   "+Item.Money(total):"Нет цены продажи";
        difference.Text=$"Чистая выручка за {q} шт."+(net>0&&dealer>0&&net!=dealer?"    /    +"+Item.Money(Math.Abs(net-dealer)):"");
        string info=i.Extra(catalog,Book);
        var goals=Book.Goals.Where(g=>g.Ids.Contains(i.Id)).OrderBy(g=>prefs.Have(g)>=g.Count).ThenBy(g=>g.Kind).ToList();
        if(resetTab){tab=info.Length>0?2:goals.Count>0?0:1;resetTab=false;}
        tabs[0].Text="Цели   "+goals.Count(g=>prefs.Have(g)<g.Count);
        for(int j=0;j<3;j++){tabs[j].BackColor=j==tab?Field:Surface;tabs[j].ForeColor=j==tab?Accent:Muted;}
        go.Visible=tab==0&&goals.Count>0;
        if(tab==0)foreach(var g in goals){
            int remaining=g.Count-prefs.Have(g);
            notes.Items.Add(new Line(g.Kind+"   /   "+g.Target+(g.Fir?"  ·  из рейда":""),remaining==0?"Собрано":"Ещё "+remaining,remaining==0?Mint:Accent));
        }
        if(tab==1)foreach(var str in i.Offers.Split("   ·   ",StringSplitOptions.RemoveEmptyEntries)){
            int pos=str.IndexOf(' ');if(pos>0)notes.Items.Add(new Line(str[..pos],str[(pos+1)..],str.StartsWith(i.Trader+" ")?Mint:White));
        }
        notes.Visible=notes.Items.Count>0;extra.Visible=notes.Items.Count==0;
        extra.Text=tab==2?(info.Length==0?Title(i):info)+"\n\nTarkov.dev    /    "+Stamp(i):tab==0?"Для этого предмета нет целей в списке.":"Нет предложений торговцев.";
    }
}
