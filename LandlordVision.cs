using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;

sealed class CardReadout {
    public string Hand="",Table="",Dead="";
    public int Landlord=-1,Owner=-1,Next,Previous;
    public bool MyTurn,Lobby;
    public CardReadout Copy(){return (CardReadout)MemberwiseClone();}
    public string Key(){return String.Join("|",Hand,Table,Dead,Landlord,Owner,Next,Previous,MyTurn,Lobby);}
    public string Partial(){
        if(Lobby)return "游戏大厅或房间 · 等待发牌";
        string hand=Hand==""?"手牌未读到":"手牌 "+Hand;
        if(!MyTurn)return hand+" · 等待识别我的出牌回合";
        if(Hand=="" || Owner<0 || (Owner!=0 && Table==""))return hand+" · "+(Owner==0?"领出":"请核对桌面牌组");
        string hint=LandlordRules.CardOnlyHint(Hand,Owner==0?"":Table);
        var missing=new List<string>();
        if(Landlord<0)missing.Add("地主位置");
        if(Next==0)missing.Add("下家张数");
        if(Previous==0)missing.Add("上家张数");
        return hand+" · "+hint+"\n"+(missing.Count==0?"请核对牌数":"胜率缺少："+String.Join("、",missing));
    }
    public LandlordRules.Position Position(){
        if(!MyTurn)throw new FormatException("等待出牌按钮或确认当前回合");
        if(Hand=="")throw new FormatException("手牌未读全");
        if(Landlord<0)throw new FormatException("地主位置未确定");
        if(Next<1||Previous<1)throw new FormatException("两家的剩余张数未读全");
        if(Owner<0 || (Owner!=0 && Table==""))throw new FormatException("请确认领出或要跟的牌");
        var p=new LandlordRules.Position{Hand=LandlordRules.Parse(Hand),Dead=LandlordRules.Parse(Dead),
            Lead=Owner==0?null:LandlordRules.Identify(LandlordRules.Parse(Table)),Landlord=Landlord,Owner=Owner,Next=Next,Previous=Previous};
        p.Pool();return p;
    }
}

static class LandlordVision {
    internal sealed class Row {
        public string Text; public double X,Y;
        public Row(string t,double x,double y){Text=t;X=x;Y=y;}
    }
    static string Ranks(string s){
        s=s.Replace("♠","").Replace("♥","").Replace("♦","").Replace("♣","").Replace(" ","").Trim();
        // X/Y are manual-entry conventions. Do not infer joker colours from "JOKER".
        if(s.IndexOfAny(new[]{'X','Y','T'})>=0)return "";
        try {return LandlordRules.Display(LandlordRules.Parse(s));}catch(FormatException){return "";}
    }
    public static CardReadout Infer(List<Row> rows){
        var p=new CardReadout();var hands=new List<Row>();var table=new List<Row>();
        var landlords=new HashSet<int>();var counts=new[]{new HashSet<int>(),new HashSet<int>(),new HashSet<int>()};
        bool passButton=false;
        foreach(var row in rows){
            string t=row.Text.Replace(" ","");string ranks=Ranks(t);
            if(t.Contains("斗地主合集")||t.Contains("棋牌合集")||t.Contains("邀请微信好友")||t.Contains("好友房仅供娱乐"))p.Lobby=true;
            if(row.Y>.60 && row.Y<.95 && ranks!="")hands.Add(new Row(ranks,row.X,row.Y));
            if(t=="地主"){landlords.Add(row.Y>.65?0:row.X>.67?1:row.X<.33?2:-1);}
            if(row.Y>.14 && row.Y<.65 && (row.X<.20||row.X>.80)){
                int n;if(int.TryParse(t.TrimEnd('张'),out n)&&n>=1&&n<=20)counts[row.X>.5?1:2].Add(n);
            }
            if(row.Y>.20 && row.Y<.60 && row.X>.19&&row.X<.81 && ranks!="")
                table.Add(new Row(ranks,row.X,row.Y));
            bool controls=row.Y>.36 && row.Y<.84 && row.X>.15 && row.X<.85;
            // Windows OCR often returns adjacent buttons as one line.
            string buttons=System.Text.RegularExpressions.Regex.Replace(t,"[0-9（）()秒:：|]+","");
            string unused=System.Text.RegularExpressions.Regex.Replace(buttons,"要不起|不出|不要|过牌|提示|重选|出牌","");
            if(controls && unused=="" && buttons!="" && buttons!="提示" && buttons!="重选"){
                p.MyTurn=true;
                if(buttons.Contains("不出")||buttons.Contains("不要")||buttons.Contains("过牌")||buttons.Contains("要不起"))passButton=true;
            }
        }
        p.Hand=HandLine(hands);
        if(p.Lobby)return new CardReadout{Lobby=true};
        if(landlords.Count==1)p.Landlord=landlords.First();
        if(counts[1].Count==1)p.Next=counts[1].First();
        if(counts[2].Count==1)p.Previous=counts[2].First();
        int size=LandlordRules.Parse(p.Hand).Sum();
        if(p.Next>17 && p.Previous<=17)p.Landlord=1;
        if(p.Previous>17 && p.Next<=17)p.Landlord=2;
        if(size==20){p.Landlord=0;if(p.Next==0)p.Next=17;if(p.Previous==0)p.Previous=17;}
        if(table.Count>0 && passButton && table.Max(r=>r.Y)-table.Min(r=>r.Y)<.03 &&
            (table.All(r=>r.X<.46)||table.All(r=>r.X>.54))){
            string text=String.Concat(table.OrderBy(r=>r.X).Select(r=>r.Text));
            try {LandlordRules.Identify(LandlordRules.Parse(text));p.Table=text;p.Owner=table[0].X<.46?2:1;}
            catch(FormatException){}
        }
        if(p.MyTurn && !passButton && table.Count==0 && (size==20 || rows.Any(r=>r.Text.Contains("自由出牌")||r.Text.Contains("首出"))))p.Owner=0;
        return p;
    }
    static string HandLine(List<Row> rows){
        // Ignore small unrelated numeric labels on a different baseline.
        // Two plausible card rows (e.g. raised cards) require confirmation.
        var lines=new List<List<Row>>();
        foreach(var row in rows.OrderBy(r=>r.Y)){
            if(lines.Count==0 || row.Y-lines.Last()[0].Y>.032)lines.Add(new List<Row>());
            lines.Last().Add(row);
        }
        var candidates=new List<string>();
        foreach(var line in lines){
            string s=String.Concat(line.OrderBy(r=>r.X).Select(r=>r.Text));
            try{var cards=LandlordRules.Parse(s);if(cards.Sum()<=20)candidates.Add(LandlordRules.Display(cards));}
            catch(FormatException){}
        }
        if(candidates.Count==1)return candidates[0];
        var strong=candidates.Where(s=>LandlordRules.Parse(s).Sum()>=3).ToList();
        return strong.Count==1?strong[0]:"";
    }
    static Task<T> Finish<T>(Windows.Foundation.IAsyncOperation<T> operation){
        var completion=new TaskCompletionSource<T>();
        operation.Completed=(op,status)=>{
            try {completion.TrySetResult(op.GetResults());}
            catch(Exception ex){completion.TrySetException(ex);}
        };
        return completion.Task;
    }
    internal static int SidebarWidth(Bitmap frame){
        int w=frame.Width,h=frame.Height;
        if(w<1.95*h)return 0;
        // The WeChat PC extension pane is docked left of a 16:9 game canvas.
        // Locate its actual vertical seam rather than scaling seat coordinates
        // against the width of the entire host window.
        int begin=Math.Max(w/10,w-(int)(h*1.85)),end=Math.Min(w/2,w-(int)(h*1.50));
        int best=0,peak=0;
        for(int x=begin;x<end;x+=2){
            int hits=0;
            for(int i=2;i<19;i++){
                int y=h*i/20;
                Color a=frame.GetPixel(x-3,y),b=frame.GetPixel(x+3,y);
                if(Math.Min(a.R,Math.Min(a.G,a.B))>175 &&
                   Math.Abs(a.R-b.R)+Math.Abs(a.G-b.G)+Math.Abs(a.B-b.B)>110)hits++;
            }
            if(hits>peak){peak=hits;best=x;}
        }
        return peak>=7?best:0;
    }
    public static async Task<CardReadout> Read(Bitmap frame){
        int left=SidebarWidth(frame);
        if(left==0)return await ReadGame(frame);
        using(var game=frame.Clone(new Rectangle(left,0,frame.Width-left,frame.Height),PixelFormat.Format32bppArgb))
            return await ReadGame(game);
    }
    static async Task<CardReadout> ReadGame(Bitmap frame){
        var rows=await ReadRows(frame);var input=Infer(rows);
        if(input.Lobby)return input;
        if(input.MyTurn && input.Hand==""){
            int top=(int)(frame.Height*.6),bottom=(int)(frame.Height*.94);
            using(var strip=frame.Clone(new Rectangle(0,top,frame.Width,bottom-top),PixelFormat.Format32bppArgb))
            using(var large=new Bitmap(strip,Math.Min(2400,strip.Width*2),Math.Min(1200,strip.Height*2))){
                var local=await ReadRows(large);
                var retry=rows.Where(r=>r.Y<=.60||r.Y>=.95||Ranks(r.Text)=="").ToList();
                retry.AddRange(local.Where(r=>Ranks(r.Text)!="").Select(r=>new Row(r.Text,r.X,(top+r.Y*strip.Height)/frame.Height)));
                input=Infer(retry);
            }
        }
        if(input.MyTurn && input.Owner<0 && input.Table=="" &&
            rows.Any(r=>new[]{"不出","不要","过牌","要不起"}.Contains(r.Text))){
            var glyphs=CardGlyphs.Table(frame);
            if(glyphs.Count>0 && glyphs.All(r=>r.Text!="?") && glyphs.Max(r=>r.Y)-glyphs.Min(r=>r.Y)<.025 &&
               (glyphs.All(r=>r.X<.46)||glyphs.All(r=>r.X>.54))){
                string ranks=String.Concat(glyphs.OrderBy(r=>r.X).Select(r=>r.Text));
                try{
                    LandlordRules.Identify(LandlordRules.Parse(ranks));input.Table=ranks;input.Owner=glyphs[0].X<.5?2:1;
                }catch(FormatException){}
            }
        }
        return input;
    }
    internal static async Task<List<Row>> ReadRows(Bitmap frame){
        var engine=OcrEngine.TryCreateFromUserProfileLanguages();
        if(engine==null)throw new InvalidOperationException("Windows OCR 语言不可用");
        using(var buffer=new MemoryStream()){
            frame.Save(buffer,ImageFormat.Bmp);
            using(var stream=new InMemoryRandomAccessStream()){
                using(var writer=new DataWriter(stream)){
                    writer.WriteBytes(buffer.ToArray());await Finish<uint>(writer.StoreAsync());writer.DetachStream();
                }
                stream.Seek(0);
                var decoder=await Finish<BitmapDecoder>(BitmapDecoder.CreateAsync(stream));
                using(var bitmap=await Finish<SoftwareBitmap>(decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8,BitmapAlphaMode.Ignore))){
                    var result=await Finish<OcrResult>(engine.RecognizeAsync(bitmap));
                    var rows=new List<Row>();
                    foreach(var line in result.Lines){
                        // OCR may join several separate UI elements into one line.
                        // Split at large horizontal gaps, keeping adjacent rank glyphs together.
                        string text="";double l=0,r=0,cy=0,height=0;
                        foreach(var word in line.Words){
                            var box=word.BoundingRect;
                            if(text!="" && box.X-r>Math.Max(2.7*height,frame.Width*.048)){
                                rows.Add(new Row(text,(l+r)/(2*frame.Width),cy/frame.Height));text="";
                            }
                            if(text==""){l=box.X;cy=box.Y+box.Height/2;}
                            text+=word.Text;r=box.X+box.Width;height=box.Height;
                        }
                        if(text!="")rows.Add(new Row(text,(l+r)/(2*frame.Width),cy/frame.Height));
                    }
                    return rows;
                }
            }
        }
    }
}
