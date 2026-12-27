using System.Text.RegularExpressions;

record MatchResult(Item Item, int Penalty,Item[]? Variants=null,int? Quantity=null){
    public const int Limit=3;
    public string VariantText(bool ru){
        var rows=Variants!;
        if(rows.Length>Limit)return $"Совпадений больше {Limit}. Наведите на полное название или уточните модель в поиске.";
        return string.Join("\n\n",rows.Select((i,n)=>{
            string name=ru?i.Ru:i.En;
            string best=i.Best>0?Item.Money(i.Best):"—";
            return $"{n+1}. {name}\nБарахолка  {i.Market}     ·     {i.Trader}  {best}";
        }));
    }
}
partial class Catalog
{
    // OCR often switches alphabets within the model and caliber.
    static string Fold(string key) => string.Create(key.Length,key,(span,s)=>{
        const string src="авекмнорстухі", dst="abekmhopctyxi";
        for(int i=0;i<s.Length;i++){
            int at=src.IndexOf(s[i]);
            span[i]=at<0?s[i]:dst[at];
        }
    });
    readonly ILookup<string,Item> tokenIndex=rows.SelectMany(i=>(i.Ru+" "+i.En).Replace('-',' ').Split(' ')
        .Select(w=>Fold(Key(w))).Where(w=>w.Length>=3).Distinct().Select(w=>(w,i))).ToLookup(x=>x.w,x=>x.i);
    readonly ILookup<string,Item> duplicates=rows.SelectMany(i=>new[]{Key(i.Ru),Key(i.En)}.Distinct().Select(k=>(k,i))).ToLookup(x=>x.k,x=>x.i);
    readonly Dictionary<Item,string[]> searchIndex=rows.ToDictionary(i=>i,i=>i.Aliases.Select(Fold).Distinct().ToArray());
    static Dictionary<string,Item?> Index(IEnumerable<(string Name,Item Item)> names){
        var result=new Dictionary<string,Item?>();
        foreach(var (name,item) in names){
            if(name.Length==0)continue;
            if(!result.TryAdd(name,item)&&result[name]!=item)result[name]=null;
        }
        return result;
    }
    readonly Dictionary<string,Item?> full=Index(rows.SelectMany(i=>new[]{i.Ru,i.En}.Select(n=>(Fold(Key(n)),i))));
    readonly Dictionary<string,Item?> aliases=Index(rows.SelectMany(i=>i.Aliases.Select(a=>(Fold(a),i))));
    readonly ILookup<int,(string Name,string Visual,Item Item)> lengths=rows.SelectMany(i=>new[]{i.Ru,i.En}
        .Select(n=>Fold(Key(n))).Select(n=>(Name:n,Visual:VisualKey(n),Item:i))).ToLookup(x=>x.Name.Length);
    static readonly Regex Extra=new(@"\s*(?:[\[(]?\s*\d+(?:[.,]\d+)?\s*(?:/\s*\d+|%|кг|kg|шт\.?)\s*[\])]?|[xх×]\s*\d+\s*шт\.?)\s*$",RegexOptions.IgnoreCase,TimeSpan.FromMilliseconds(100));
    readonly ILookup<string,Item> alternatives=rows.SelectMany(i=>i.Aliases.Select(Fold).Distinct().Select(k=>(k,i))).ToLookup(x=>x.k,x=>x.i);
    public bool Ambiguous(string text)=>Alternatives(text)!=null;
    public MatchResult? Alternatives(string text){
        var k=Fold(Key(text));
        if(k.Length<2)return null;
        var options=alternatives[k].ToArray();
        if(options.Length<2&&text.Length>6){
            var terms=text.Split(' ',StringSplitOptions.RemoveEmptyEntries).Select(t=>Fold(Key(t))).Where(t=>t.Length>=2).ToArray();
            if(terms.Length>=2&&terms.Any(t=>t.Length>=5))
                options=Items.Where(i=>searchIndex[i].Any(n=>terms.All(t=>n.Contains(t)))).ToArray();
        }
        if(options.Length<2&&k.Length>=5&&text.Split(' ',StringSplitOptions.RemoveEmptyEntries).Length<=6)
            options=Items.Where(i=>searchIndex[i].Any(a=>a.StartsWith(k,StringComparison.Ordinal))).ToArray();
        return options.Length>1?new(options[0],45,options):null;
    }
    public Item? Identify(string text)=>MatchName(text) is {Variants:null} hit?hit.Item:null;
    public MatchResult? MatchName(string text,bool approximate=true){
        string key=Key(text.Replace('×','x'));
        if(exact.TryGetValue(key,out var item)){
            if(item!=null)return new(item,0);
            var variants=duplicates[key].ToArray();
            return new(variants[0],0,variants);
        }
        string k=Fold(key);
        if(full.TryGetValue(k,out item))return item==null?null:new(item,1);
        if(k.Length>=2&&aliases.TryGetValue(k,out item)&&item!=null)return new(item,16);
        string clean=Extra.Replace(text,"");
        if(clean!=text&&MatchName(clean,false) is {} stripped)return stripped with{Penalty=stripped.Penalty+3};
        if(k.Length>180)return null;
        if(k.Length>=7&&visual.TryGetValue(VisualKey(k),out var similar)&&similar!=null)return new(similar,12);
        if(k.Length<8)return null;
        // A distinctive missing word is safer to recover than a different numeric caliber.
        if(k.Length>=8 && approximate){
            var words=text.Replace('-',' ').Split([' ', '\t', '\n'],StringSplitOptions.RemoveEmptyEntries)
                .Select(w=>Fold(Key(w))).Where(w=>w.Length>=3).Distinct().ToArray();
            if(words.Length>=2){
                var candidates=words.Select(w=>tokenIndex[w]).OrderBy(x=>x.Count()).First();
                var matches=candidates.Where(i=>searchIndex[i].Any(n=>n.Length>=k.Length&&n.Length-k.Length<=16
                    &&SameNumbers(k,n)&&words.All(w=>n.Contains(w)))).Distinct().Take(2).ToArray();
                if(matches.Length==1)return new(matches[0],23);
            }
        }
        // Allow surrounding UI text but prefer the longest complete name.
        for(int trim=1;trim<=Math.Min(18,k.Length-8);trim++){
            Item? found=null;
            for(int start=0;start<=trim;start++){
                if(!full.TryGetValue(k.Substring(start,k.Length-trim),out var candidate)||candidate==null)continue;
                if(found!=null&&candidate!=found)return null;
                found=candidate;
            }
            if(found!=null)return new(found,10+trim);
        }
        if(!approximate)return null;
        int max=Math.Min(4,Math.Max(1,k.Length/12)),best=max+1;
        Item? match=null;var visualInput=VisualKey(k);
        for(int len=k.Length-max;len<=k.Length+max;len++)
        foreach(var (name,visualName,row) in lengths[len]){
            bool digits=SameNumbers(k,name);
            if(!digits&&!SameNumbers(visualInput,visualName))continue;
            int d=digits?Distance(k,name,Math.Min(max,best)):Distance(visualInput,visualName,Math.Min(max,best))+1;
            if(d>max||d>best)continue;
            if(d==best&&match!=row){match=null;continue;}
            best=d;match=row;
        }
        return match==null?null:new(match,18+best*3);
    }
    // Permit letter/digit OCR substitutions only when the resulting model is unique.
    static string VisualKey(string k)=>k.Replace('o','0').Replace('з','3').Replace('б','6')
        .Replace('i','1').Replace('l','1').Replace('s','5').Replace('b','8');
    readonly Dictionary<string,Item?> visual=Index(rows.SelectMany(i=>new[]{i.Ru,i.En}.Select(n=>(VisualKey(Fold(Key(n))),i))));
    static bool SameNumbers(string a,string b){
        int j=0;
        foreach(char c in a){
            if(!char.IsDigit(c))continue;
            while(j<b.Length&&!char.IsDigit(b[j]))j++;
            if(j==b.Length||b[j++]!=c)return false;
        }
        while(j<b.Length)if(char.IsDigit(b[j++]))return false;
        return true;
    }
    static int Distance(string a,string b,int limit){
        Span<int> row=stackalloc int[b.Length+1];
        for(int j=0;j<=b.Length;j++)row[j]=j;
        for(int i=1;i<=a.Length;i++){
            int prev=row[0],min=row[0]=i;
            for(int j=1;j<=b.Length;j++){
                int old=row[j];
                row[j]=Math.Min(Math.Min(old,row[j-1])+1,prev+(a[i-1]==b[j-1]?0:1));
                min=Math.Min(min,row[j]);prev=old;
            }
            if(min>limit)return limit+1;
        }
        return row[b.Length];
    }
}

record Fragment(string Text,double X,double Y,double Right,double Height){
    double Distance=>Math.Sqrt(Math.Pow(Math.Max(0,Math.Max(X,-Right)),2)+Math.Pow(Y+Height/2,2));
    public static MatchResult? Resolve(List<Fragment> lines,Catalog catalog,out MatchResult? ambiguous){
        // Windows sometimes splits the two alphabets into separate blocks at the same baseline.
        var merged=new List<Fragment>();
        foreach(var part in lines.OrderBy(l=>l.X)){
            var idx=merged.FindLastIndex(l=>part.X-l.Right is >=-3 and <48 &&
                Math.Abs(l.Y+l.Height/2-part.Y-part.Height/2)<Math.Max(5,part.Height*.45));
            if(idx<0)merged.Add(part);
            else merged[idx]=merged[idx] with{Text=merged[idx].Text+" "+part.Text,Right=part.Right};
        }
        var hits=new List<(MatchResult Match,double Score)>();
        ambiguous=null;
        foreach(var first in merged.Concat(lines).Distinct().Where(l=>l.Distance<145).OrderBy(l=>l.Distance).Take(10)){
            var line=first;
            string text=line.Text;
            for(int count=1;count<=4;count++){
                var match=catalog.MatchName(text);
                if(match!=null){
                    double score=first.Distance+match.Penalty-Math.Min(text.Length,60)*.55;
                    if(match.Penalty==16&&text.Length<10)score+=35;
                    hits.Add((match,score));
                }else if(first.Distance<65&&ambiguous==null&&count==1)ambiguous=catalog.Alternatives(text);
                var next=merged.Where(l=>l.Y-line.Y>line.Height*.55&&l.Y-line.Y<Math.Max(32,line.Height*2.35)
                    &&(Math.Abs(l.X-first.X)<65||Math.Abs(l.Right-first.Right)<50||Math.Abs(l.X+l.Right-first.X-first.Right)<72)).OrderBy(l=>l.Y+Math.Abs(l.X-first.X)*.3).FirstOrDefault();
                if(next==null)break;
                text+=" "+next.Text;
                line=next;
            }
        }
        return hits.OrderBy(h=>h.Score).FirstOrDefault().Match;
    }
}
