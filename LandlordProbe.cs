using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

class LandlordProbe {
    static void Check(bool ok,string label){if(!ok)throw new Exception(label);}
    static LandlordRules.Play P(string ranks){return LandlordRules.Identify(LandlordRules.Parse(ranks));}
    static void Main(){
        Check(P("34567").Type=="顺子" && P("45678").Beats(P("34567")),"straight");
        Check(P("33344478").Type=="飞机带单" && P("3334447788").Type=="飞机带对","plane");
        Check(P("33334455").Type=="四带两对" && P("334455").Type=="连对","pairs");
        Check(P("XY").Beats(P("2222")) && !P("2222").Beats(P("XY")),"rocket");
        bool invalid=false;try{P("JQKA2");}catch(FormatException){invalid=true;}Check(invalid,"2 in straight");
        var rows=new List<LandlordVision.Row>{
            new LandlordVision.Row("3 3 3 4 4 4 5 5 5 6 6 6 7 7 7 8 8 8 9 9",.5,.78),
            new LandlordVision.Row("出牌",.65,.59)};
        var opening=LandlordVision.Infer(rows);
        Check(opening.Landlord==0&&opening.Next==17&&opening.Previous==17&&opening.Owner==0,"opening recognition");
        var result=LandlordRules.Estimate(opening.Position(),2);Check(result.Contains("模拟胜率"),"opening rollout");
        rows=new List<LandlordVision.Row>{
            new LandlordVision.Row("2",.5,.8),new LandlordVision.Row("地主",.9,.2),
            new LandlordVision.Row("3张",.91,.35),new LandlordVision.Row("4张",.1,.31),
            new LandlordVision.Row("A",.35,.44),new LandlordVision.Row("不出",.48,.61)};
        var end=LandlordVision.Infer(rows);Check(end.Owner==2&&end.Landlord==1,"follow recognition");
        Check(LandlordRules.Estimate(end.Position(),8).Contains("100%"),"farmer winning last card");
        rows.RemoveAt(4);var ambiguous=LandlordVision.Infer(rows);
        invalid=false;try{ambiguous.Position();}catch(FormatException){invalid=true;}Check(invalid,"missing trick");
        var split=LandlordVision.Infer(new List<LandlordVision.Row>{
            new LandlordVision.Row("AA",.36,.74),new LandlordVision.Row("22",.49,.746),
            new LandlordVision.Row("3",.11,.915),new LandlordVision.Row("不出 提示 出牌",.5,.57),
            new LandlordVision.Row("Q",.27,.44),new LandlordVision.Row("Q",.32,.445)});
        Check(split.Hand=="AA22"&&split.MyTurn&&split.Table=="QQ"&&split.Owner==2,"footer and split OCR words");
        Check(split.Partial().Contains("可跟")&&split.Partial().Contains("下家张数"),"legal hint with missing counts");
        Check(LandlordVision.Infer(new List<LandlordVision.Row>{new LandlordVision.Row("棋牌合集",.2,.75)}).Lobby,"lobby");
        using(var frame=new Bitmap(1396,597))using(var g=Graphics.FromImage(frame)){
            g.Clear(Color.SteelBlue);g.FillRectangle(Brushes.White,0,0,415,597);
            Check(Math.Abs(LandlordVision.SidebarWidth(frame)-415)<=4,"WeChat side panel viewport");
        }
        Console.WriteLine("Passed: classic card types, team rollout, opening/follow parameter inference and incomplete states.");
    }
}
