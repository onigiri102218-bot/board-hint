using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

// Seats run in play order: self, next, previous. Ranks run from 3 to big joker.
static class LandlordRules {
    internal const string Symbols="3456789TJQKA2XY";
    public static int[] Parse(string text){
        var hand=new int[15];
        text=(text??"").ToUpperInvariant().Replace("10","T").Replace("小王","X").Replace("大王","Y");
        foreach(char ch in text){
            if(char.IsWhiteSpace(ch)||ch==','||ch=='，')continue;
            int rank=Symbols.IndexOf(ch);
            if(rank<0||++hand[rank]>(rank>=13?1:4))throw new FormatException("牌点无效或同点数过多");
        }
        return hand;
    }
    public static string Display(int[] cards){
        var s=new StringBuilder();
        for(int r=0;r<15;r++)for(int k=0;k<cards[r];k++)s.Append(Symbols[r]);
        return s.ToString().Replace("T","10").Replace("X","小王").Replace("Y","大王");
    }
    public sealed class Play {
        public int[] Cards; public int Rank,Size; public string Type;
        public bool Beats(Play lead){
            if(lead==null)return true;
            if(Type=="王炸")return lead.Type!="王炸";
            if(Type=="炸弹" && lead.Type!="炸弹")return lead.Type!="王炸";
            return Type==lead.Type && Size==lead.Size && Rank>lead.Rank;
        }
    }
    static void Add(List<Play> moves,int[] core,int high,string type,Play target){
        var play=new Play{Cards=core,Rank=high,Type=type,Size=core.Sum()};
        if(play.Beats(target))moves.Add(play);
    }
    // Pick cheap kickers for rollout speed. Parsing a table play uses precisely
    // its cards, so every possible kicker rank can be recognised.
    static void Wings(List<Play> list,int[] hand,int[] core,int high,int groups,int each,string name,Play target){
        var cards=(int[])core.Clone();
        for(int r=0;r<15 && groups>0;r++){
            if(core[r]>0)continue;
            int take=each==1?Math.Min(groups,hand[r]):hand[r]>=2?1:0;
            cards[r]=take*each;groups-=take;
        }
        if(groups==0)Add(list,cards,high,name,target);
    }
    public static List<Play> Moves(int[] hand,Play target){
        var list=new List<Play>();
        for(int r=0;r<15;r++)for(int count=1;count<=hand[r];count++){
            var core=new int[15];core[r]=count;
            Add(list,core,r,new[]{"","单张","对子","三张","炸弹"}[count],target);
            if(count>=3){
                int groups=count==3?1:2;
                Wings(list,hand,core,r,groups,1,count==3?"三带一":"四带二",target);
                Wings(list,hand,core,r,groups,2,count==3?"三带对":"四带两对",target);
            }
        }
        if(hand[13]+hand[14]==2){var rocket=new int[15];rocket[13]=rocket[14]=1;Add(list,rocket,14,"王炸",target);}
        for(int count=1;count<=3;count++)for(int lo=0;lo<12;lo++){
            int min=count==1?5:count==2?3:2;
            for(int hi=lo;hi<12 && hand[hi]>=count;hi++){
                int groups=hi-lo+1;if(groups<min)continue;
                var core=new int[15];for(int k=lo;k<=hi;k++)core[k]=count;
                Add(list,core,hi,count==1?"顺子":count==2?"连对":"飞机",target);
                if(count==3){
                    Wings(list,hand,core,hi,groups,1,"飞机带单",target);
                    Wings(list,hand,core,hi,groups,2,"飞机带对",target);
                }
            }
        }
        return list;
    }
    public static Play Identify(int[] cards){
        if(cards.Sum()==0)return null;
        var match=Moves(cards,null).FirstOrDefault(m=>m.Size==cards.Sum());
        if(match==null)throw new FormatException("桌面牌组不符合经典牌型");
        return match;
    }
    public sealed class Position {
        public int[] Hand,Dead;public Play Lead;public int Landlord,Owner,Next,Previous;
        public List<int> Pool(){
            if(Hand==null||Dead==null||Landlord<0||Landlord>2||Next<1||Previous<1||
                Next>(Landlord==1?20:17)||Previous>(Landlord==2?20:17)||Hand.Sum()<1||Hand.Sum()>(Landlord==0?20:17)||
                (Lead!=null && Owner!=1 && Owner!=2))throw new FormatException("请核对身份、余牌数和出牌者");
            var pool=new List<int>();
            for(int r=0;r<15;r++){
                int left=(r<13?4:1)-Hand[r]-Dead[r]-(Lead==null?0:Lead.Cards[r]);
                if(left<0)throw new FormatException("已知牌超过一副牌的数量");
                for(int k=0;k<left;k++)pool.Add(r);
            }
            if(pool.Count<Next+Previous)throw new FormatException("双方余牌数超过未见牌数");
            return pool;
        }
    }
    static double Priority(Play m,int[] hand,Play lead){
        double score=m.Size*4-m.Rank*.16;
        if(m.Size==hand.Sum())return 10000;
        if(m.Type=="炸弹"||m.Type=="王炸")score-=32;
        for(int r=0;r<15;r++)if(m.Cards[r]>0&&hand[r]>m.Cards[r])score-=hand[r]==4?12:2;
        return score;
    }
    public static string CardOnlyHint(string handText,string table){
        var hand=Parse(handText);var lead=Identify(Parse(table));
        var play=Moves(hand,lead).OrderByDescending(m=>Priority(m,hand,lead)).FirstOrDefault();
        return play==null?"无牌可压，可过牌":(lead==null?"可领出 ":"可跟 ")+Display(play.Cards);
    }
    static bool SameTeam(int a,int b,int landlord){return (a==landlord)==(b==landlord);}
    static bool Roll(int[][] hands,Position p,Play first){
        int seat=0,owner=p.Owner,passes=p.Lead!=null&&owner==1?1:0;
        Play target=p.Lead;
        for(int t=0;t<180;t++,seat=(seat+1)%3){
            Play action=first;
            if(t>0){
                var options=Moves(hands[seat],target);
                double best=double.NegativeInfinity;action=null;
                foreach(var m in options){
                    double value=Priority(m,hands[seat],target);
                    if(value>best){best=value;action=m;}
                }
                if(target!=null && SameTeam(owner,seat,p.Landlord) && best<10000)action=null;
            }
            if(action==null){if(++passes==2){target=null;passes=0;}continue;}
            for(int r=0;r<15;r++)hands[seat][r]-=action.Cards[r];
            if(hands[seat].Sum()==0)return SameTeam(0,seat,p.Landlord);
            owner=seat;target=action;passes=0;
        }
        throw new InvalidOperationException("模拟未结束");
    }
    public static string Estimate(Position p,int trials){
        var unseen=p.Pool().ToArray();
        var options=Moves(p.Hand,p.Lead).OrderByDescending(m=>Priority(m,p.Hand,p.Lead)).Take(3).ToList();
        if(p.Lead!=null)options.Add(null);
        int[] wins=new int[options.Count];var random=new Random(2637);
        for(int n=0;n<trials;n++){
            for(int i=unseen.Length-1;i>0;i--){int j=random.Next(i+1),v=unseen[j];unseen[j]=unseen[i];unseen[i]=v;}
            var right=new int[15];var left=new int[15];
            for(int i=0;i<p.Next+p.Previous;i++)(i<p.Next?right:left)[unseen[i]]++;
            for(int i=0;i<options.Count;i++)
                if(Roll(new[]{(int[])p.Hand.Clone(),(int[])right.Clone(),(int[])left.Clone()},p,options[i]))wins[i]++;
        }
        int best=Array.IndexOf(wins,wins.Max());var pick=options[best];
        return (pick==null?"过牌":pick.Type+" "+Display(pick.Cards))+"  ·  本方模拟胜率 "+(100.0*wins[best]/trials).ToString("0")+"%  ("+wins[best]+"/"+trials+")";
    }
}
