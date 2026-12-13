using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;

// A fast xiangqi analyser. It generates moves directly per piece, checks the
// king instead of every enemy piece, and runs an iterative deepening alpha-beta
// search. The root is searched move by move so every candidate gets a score that
// can be turned into a displayed probability.
sealed class Candidate {
    public Xiangqi.Move Move;
    public int Cp;
    public double Probability;
    public string Text = "";
}
sealed class Analysis {
    public List<Candidate> Candidates = new List<Candidate>();
    public int Depth;
    public long Nodes;
    public long ElapsedMs;
    public string Engine = "内置搜索";
    public bool External;
    public bool Mate;
    public string Note = "";
    public string Kind = "搜索评分";
}
static class ChessEngine {
    public const int MateScore = 30000, Infinity = 100000;
    static readonly int[] value = {0,6000,120,130,260,600,300,70};
    static readonly string[] cn={"零","一","二","三","四","五","六","七","八","九"};
    static string Digit(int side,int n){return side==1?cn[n]:n.ToString();}
    static readonly int[,] kingOffsets = {{1,0},{-1,0},{0,1},{0,-1}};
    static readonly int[,] advisorOffsets = {{1,1},{1,-1},{-1,1},{-1,-1}};
    static readonly int[,] horseOffsets = {{1,2},{2,1},{2,-1},{1,-2},{-1,-2},{-2,-1},{-2,1},{-1,2}};
    static ChessEngine(){zobrist=new ulong[14,90];var rnd=new Random(3319);
        for(int p=0;p<14;p++)for(int q=0;q<90;q++){var buf=new byte[8];rnd.NextBytes(buf);zobrist[p,q]=BitConverter.ToUInt64(buf,0);}
        sideKey=(ulong)rnd.Next()<<32|(uint)rnd.Next();}
    static readonly ulong[,] zobrist;
    static readonly ulong sideKey;

    static int Code(Xiangqi.Move m){return (m.from.X*10+m.from.Y)*100+(m.to.X*10+m.to.Y);}
    static bool Palace(int s,int x,int y){return x>=3&&x<=5&&(s==1?y>=7&&y<=9:y>=0&&y<=2);}
    static bool Inside(int x,int y){return x>=0&&x<9&&y>=0&&y<10;}
    public static bool LegalMove(int[,] b,Xiangqi.Move m,int s){
        int cap=b[m.to.X,m.to.Y];
        b[m.to.X,m.to.Y]=b[m.from.X,m.from.Y];b[m.from.X,m.from.Y]=0;
        bool ok=!Attacked(b,s);
        b[m.from.X,m.from.Y]=b[m.to.X,m.to.Y];b[m.to.X,m.to.Y]=cap;
        return ok;
    }
    public static int Make(int[,] b,Xiangqi.Move m){int cap=b[m.to.X,m.to.Y];b[m.to.X,m.to.Y]=b[m.from.X,m.from.Y];b[m.from.X,m.from.Y]=0;return cap;}
    public static void Unmake(int[,] b,Xiangqi.Move m,int cap){b[m.from.X,m.from.Y]=b[m.to.X,m.to.Y];b[m.to.X,m.to.Y]=cap;}
    static void Push(List<Xiangqi.Move> list,int[,] b,int s,int x,int y,int i,int j){
        if(!Inside(i,j)||Math.Sign(b[i,j])==s)return;
        list.Add(new Xiangqi.Move{from=new Point(x,y),to=new Point(i,j)});
    }
    public static List<Xiangqi.Move> Pseudo(int[,] b,int s){
        var list=new List<Xiangqi.Move>(48);
        for(int x=0;x<9;x++)for(int y=0;y<10;y++){
            int piece=b[x,y];if(Math.Sign(piece)!=s)continue;
            switch(Math.Abs(piece)){
            case 1:
                foreach(int d in new[]{0,1,2,3}){int i=x+kingOffsets[d,0],j=y+kingOffsets[d,1];if(Inside(i,j)&&Palace(s,i,j))Push(list,b,s,x,y,i,j);}
                // Flying general: the first piece along the file is the enemy king.
                for(int j=y-s;j>=0&&j<10;j-=s){int v=b[x,j];if(v==0)continue;if(v==-s*1)Push(list,b,s,x,y,x,j);break;}
                break;
            case 2:
                for(int d=0;d<4;d++){int i=x+advisorOffsets[d,0],j=y+advisorOffsets[d,1];if(Inside(i,j)&&Palace(s,i,j))Push(list,b,s,x,y,i,j);}
                break;
            case 3:
                for(int d=0;d<4;d++){int i=x+advisorOffsets[d,0]*2,j=y+advisorOffsets[d,1]*2;
                    if(!Inside(i,j)||b[x+advisorOffsets[d,0],y+advisorOffsets[d,1]]!=0)continue;
                    if(s==1?j<5:j>4)continue;Push(list,b,s,x,y,i,j);}
                break;
            case 4:
                for(int d=0;d<8;d++){int dx=horseOffsets[d,0],dy=horseOffsets[d,1],i=x+dx,j=y+dy;
                    if(!Inside(i,j))continue;
                    int lx=Math.Abs(dx)==2?x+dx/2:x,ly=Math.Abs(dy)==2?y+dy/2:y;
                    if(b[lx,ly]!=0)continue;Push(list,b,s,x,y,i,j);}
                break;
            case 5:
                foreach(int d in new[]{0,1,2,3}){
                    int dx=kingOffsets[d,0],dy=kingOffsets[d,1];
                    for(int i=x+dx,j=y+dy;Inside(i,j);i+=dx,j+=dy){
                        if(b[i,j]==0){Push(list,b,s,x,y,i,j);continue;}
                        if(Math.Sign(b[i,j])!=s)Push(list,b,s,x,y,i,j);
                        break;
                    }
                }
                break;
            case 6:
                foreach(int d in new[]{0,1,2,3}){
                    int dx=kingOffsets[d,0],dy=kingOffsets[d,1];bool screen=false;
                    for(int i=x+dx,j=y+dy;Inside(i,j);i+=dx,j+=dy){
                        if(!screen){if(b[i,j]==0){Push(list,b,s,x,y,i,j);continue;}screen=true;continue;}
                        if(b[i,j]==0)continue;
                        if(Math.Sign(b[i,j])!=s)Push(list,b,s,x,y,i,j);
                        break;
                    }
                }
                break;
            case 7:
                int forward=s==1?-1:1;
                Push(list,b,s,x,y,x,y+forward);
                if(s==1?y<=4:y>=5){Push(list,b,s,x,y,x-1,y);Push(list,b,s,x,y,x+1,y);}
                break;
            }
        }
        return list;
    }
    public static List<Xiangqi.Move> LegalMoves(int[,] b,int s){
        var pseudo=Pseudo(b,s);var legal=new List<Xiangqi.Move>(pseudo.Count);
        foreach(var m in pseudo)if(LegalMove(b,m,s))legal.Add(m);
        return legal;
    }
    public static bool Contains(List<Xiangqi.Move> moves,Xiangqi.Move m){
        foreach(var other in moves)if(other.from==m.from&&other.to==m.to)return true;
        return false;
    }
    // True when the king of side s is attacked. Advisors and elephants can never
    // reach the enemy palace, so they are not attack sources for a king.
    public static bool Attacked(int[,] b,int s){
        int kx=-1,ky=-1;
        for(int x=3;x<=5;x++)for(int y=0;y<10;y++)if(b[x,y]==s){kx=x;ky=y;}
        if(kx<0)return true;
        int e=-s;
        // Enemy king adjacent or facing on an open file.
        for(int d=0;d<4;d++){int i=kx+kingOffsets[d,0],j=ky+kingOffsets[d,1];if(Inside(i,j)&&b[i,j]==e)return true;}
        for(int j=ky-s;j>=0&&j<10;j-=s){int v=b[kx,j];if(v==0)continue;if(v==e)return true;break;}
        // Rooks attack the king directly; a cannon attacks it over exactly one
        // screen of either colour, so the first piece is always a screen.
        for(int d=0;d<4;d++){
            int dx=kingOffsets[d,0],dy=kingOffsets[d,1];bool screen=false;
            for(int i=kx+dx,j=ky+dy;Inside(i,j);i+=dx,j+=dy){
                int v=b[i,j];if(v==0)continue;
                int type=Math.Abs(v);
                if(!screen){
                    if(Math.Sign(v)==e){
                        if(type==5)return true;
                        if(dx==0&&type==1)return true;
                    }
                    screen=true;continue;
                }
                if(Math.Sign(v)==e&&type==6)return true;
                break;
            }
        }
        // Horses.
        for(int d=0;d<8;d++){
            int dx=horseOffsets[d,0],dy=horseOffsets[d,1],hx=kx+dx,hy=ky+dy;
            if(!Inside(hx,hy)||b[hx,hy]!=e*4)continue;
            int lx=Math.Abs(dx)==2?hx-dx/2:hx,ly=Math.Abs(dy)==2?hy-dy/2:hy;
            if(b[lx,ly]==0)return true;
        }
        // Pawns. Red moves toward decreasing y, black toward increasing y.
        int enemyForward=e==1?-1:1;
        if(Inside(kx,ky-enemyForward)&&b[kx,ky-enemyForward]==e*7)return true;
        bool crossed=e==1?ky<=4:ky>=5;
        if(crossed&&((Inside(kx-1,ky)&&b[kx-1,ky]==e*7)||(Inside(kx+1,ky)&&b[kx+1,ky]==e*7)))return true;
        return false;
    }
    static int Pst(int type,int s,int x,int y){
        int forward=s==1?9-y:y;
        switch(type){
        case 7: return forward*4+(x>=3&&x<=5?6:0)+(forward>=5?8:0);
        case 4: return (4-Math.Abs(x-4))*3+(y>=2&&y<=7?4:0);
        case 6: return (4-Math.Abs(x-4))*2+(forward>=4?4:0);
        case 5: return (4-Math.Abs(x-4))*2+(forward>=5?6:0);
        }
        return 0;
    }
    public static int Evaluate(int[,] b,int s){
        int score=4;
        for(int x=0;x<9;x++)for(int y=0;y<10;y++){
            int v=b[x,y];if(v==0)continue;
            int side=Math.Sign(v),type=Math.Abs(v);
            int val=value[type]+Pst(type,side,x,y);
            score+=side==s?val:-val;
        }
        return score;
    }
    static ulong Hash(int[,] b,int s){
        ulong h=s==1?sideKey:0;
        for(int x=0;x<9;x++)for(int y=0;y<10;y++){
            int v=b[x,y];if(v==0)continue;
            int idx=v>0?v-1:6-v; // red 1..7 -> 0..6, black -1..-7 -> 7..13
            h^=zobrist[idx,y*9+x];
        }
        return h;
    }
    struct Entry {public int depth,score,flag;public int move;}
    sealed class Searcher {
        readonly int[,] board;readonly int side;readonly int limitMs;
        readonly Dictionary<ulong,Entry> tt=new Dictionary<ulong,Entry>();
        readonly int[,] killers=new int[64,2];
        readonly Stopwatch watch=Stopwatch.StartNew();
        public long nodes;public bool aborted;
        public Searcher(int[,] b,int s,int ms){board=b;side=s;limitMs=ms;}
        void Tick(){if((++nodes&1023)==0&&watch.ElapsedMilliseconds>limitMs)aborted=true;}
        public int Quiesce(int color,int alpha,int beta,int ply){
            Tick();if(aborted)return 0;
            bool check=Attacked(board,color);
            if(!check){
                int stand=Evaluate(board,color);
                if(stand>=beta)return beta;
                if(stand>alpha)alpha=stand;
            }
            if(ply>=4)return check?-MateScore+ply:alpha;
            var moves=LegalMoves(board,color);
            if(moves.Count==0)return -MateScore+ply;
            var caps=new List<Xiangqi.Move>();
            foreach(var m in moves)if(check||board[m.to.X,m.to.Y]!=0)caps.Add(m);
            caps.Sort(delegate(Xiangqi.Move a,Xiangqi.Move b){
                int va=value[Math.Abs(board[a.to.X,a.to.Y])]*10-value[Math.Abs(board[a.from.X,a.from.Y])];
                int vb=value[Math.Abs(board[b.to.X,b.to.Y])]*10-value[Math.Abs(board[b.from.X,b.from.Y])];
                return vb.CompareTo(va);});
            foreach(var m in caps){
                int cap=Make(board,m);int score=-Quiesce(-color,-beta,-alpha,ply+1);Unmake(board,m,cap);
                if(aborted)return 0;
                if(score>=beta)return beta;
                if(score>alpha)alpha=score;
            }
            return alpha;
        }
        public int Search(int color,int depth,int alpha,int beta,int ply){
            Tick();if(aborted)return 0;
            if(depth<=0)return Quiesce(color,alpha,beta,ply);
            ulong key=Hash(board,color);Entry entry;int ttMove=0;
            if(tt.TryGetValue(key,out entry)){
                ttMove=entry.move;
                if(entry.depth>=depth){
                    if(entry.flag==0)return entry.score;
                    if(entry.flag==1&&entry.score>alpha)alpha=entry.score;
                    if(entry.flag==2&&entry.score<beta)beta=entry.score;
                    if(alpha>=beta)return entry.score;
                }
            }
            var moves=LegalMoves(board,color);
            if(moves.Count==0)return -MateScore+ply;
            int killerA=killers[ply,0],killerB=killers[ply,1];
            moves.Sort(delegate(Xiangqi.Move a,Xiangqi.Move b){
                int sa=Order(board,a,ttMove,killerA,killerB),sb=Order(board,b,ttMove,killerA,killerB);
                return sb.CompareTo(sa);});
            int best=-Infinity,bestMove=0,original=alpha;
            foreach(var m in moves){
                int cap=Make(board,m);int score=-Search(-color,depth-1,-beta,-alpha,ply+1);Unmake(board,m,cap);
                if(aborted)return 0;
                if(score>best){best=score;bestMove=Code(m);}
                if(score>alpha)alpha=score;
                if(alpha>=beta){
                    if(cap==0){killers[ply,1]=killers[ply,0];killers[ply,0]=Code(m);}
                    break;
                }
            }
            entry.depth=depth;entry.score=best;entry.move=bestMove;
            entry.flag=best>=beta?1:best<=original?2:0;
            tt[key]=entry;
            return best;
        }
        static int Order(int[,] b,Xiangqi.Move m,int ttMove,int killerA,int killerB){
            int code=Code(m);
            if(code==ttMove)return 1000000;
            int victim=b[m.to.X,m.to.Y];
            if(victim!=0)return 100000+value[Math.Abs(victim)]*10-value[Math.Abs(b[m.from.X,m.from.Y])];
            if(code==killerA)return 9000;
            if(code==killerB)return 8000;
            return 0;
        }
    }
    public static Analysis Analyze(int[,] position,int side,int timeMs,int multipv){
        var watch=Stopwatch.StartNew();
        var result=new Analysis();
        var moves=LegalMoves(position,side);
        if(moves.Count==0){result.Note="无合法走法";return result;}
        var board=(int[,])position.Clone();
        var searcher=new Searcher(board,side,timeMs);
        var bestScores=new int[moves.Count];var bestMoves=new List<Xiangqi.Move>(moves);
        int completed=0;
        for(int depth=1;depth<=5;depth++){
            var scores=new int[moves.Count];
            for(int i=0;i<moves.Count;i++){
                var m=moves[i];int cap=Make(board,m);
                scores[i]=-searcher.Search(-side,depth-1,-Infinity,Infinity,1);
                Unmake(board,m,cap);
                if(searcher.aborted)break;
            }
            if(searcher.aborted)break;
            bestScores=scores;completed=depth;
            if(watch.ElapsedMilliseconds>=Math.Max(60,timeMs*3/5)&&depth>=2)break;
        }
        if(completed==0){
            // Keep a legal answer even when the clock is too short for a search.
            for(int i=0;i<moves.Count;i++)bestScores[i]=Evaluate(position,side);
        }
        var order=new int[moves.Count];for(int i=0;i<order.Length;i++)order[i]=i;
        Array.Sort(order,delegate(int a,int b){return bestScores[b].CompareTo(bestScores[a]);});
        int top=Math.Max(1,Math.Min(multipv,moves.Count));
        int best=bestScores[order[0]];
        double sum=0;var probs=new double[top];
        for(int i=0;i<top;i++){probs[i]=Math.Exp((bestScores[order[i]]-best)/120.0);sum+=probs[i];}
        for(int i=0;i<top;i++){
            var m=bestMoves[order[i]];
            result.Candidates.Add(new Candidate{Move=m,Cp=bestScores[order[i]],Probability=probs[i]/sum});
        }
        result.Depth=completed;result.Nodes=searcher.nodes;result.ElapsedMs=watch.ElapsedMilliseconds;
        result.Mate=best>=MateScore-200;
        return result;
    }
    public static long Perft(int[,] b,int s,int depth){
        if(depth<=0)return 1;
        var moves=LegalMoves(b,s);
        if(depth==1)return moves.Count;
        long total=0;
        foreach(var m in moves){int cap=Make(b,m);total+=Perft(b,-s,depth-1);Unmake(b,m,cap);}
        return total;
    }
    public static string Text(int[,] board,Xiangqi.Move m,int side){
        int piece=Math.Abs(board[m.from.X,m.from.Y]);
        string[] red={"","帅","仕","相","马","车","炮","兵"};
        string[] black={"","将","士","象","马","车","炮","卒"};
        string name=side==1?red[piece]:black[piece];
        int fromFile=side==1?9-m.from.X:m.from.X+1;
        int toFile=side==1?9-m.to.X:m.to.X+1;
        string verb;
        if(m.from.Y==m.to.Y)verb="平"+Digit(side,toFile);
        else{
            bool forward=side==1?m.to.Y<m.from.Y:m.to.Y>m.from.Y;
            verb=(forward?"进":"退")+Digit(side,piece>=5?Math.Abs(m.to.Y-m.from.Y):toFile);
        }
        return name+Digit(side,fromFile)+verb;
    }
}
