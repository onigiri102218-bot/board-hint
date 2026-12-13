using System;
using System.Collections.Generic;
using System.Drawing;
using System.Text;

static class GoRules {
    static readonly int[] dx={1,-1,0,0},dy={0,0,1,-1};
    static bool Inside(int n,int x,int y){return x>=0&&x<n&&y>=0&&y<n;}
    static List<Point> Group(int[,] b,Point start,out int liberties){
        var group=new List<Point>{start};var seen=new HashSet<Point>{start};
        var empty=new HashSet<Point>();int side=b[start.X,start.Y],n=b.GetLength(0);
        for(int k=0;k<group.Count;k++)for(int d=0;d<4;d++){
            Point q=new Point(group[k].X+dx[d],group[k].Y+dy[d]);
            if(!Inside(n,q.X,q.Y))continue;
            if(b[q.X,q.Y]==0)empty.Add(q);
            if(b[q.X,q.Y]==side&&seen.Add(q))group.Add(q);
        }
        liberties=empty.Count;return group;
    }
    public static bool Same(int[,] a,int[,] b){
        if(a==null||b==null||a.GetLength(0)!=b.GetLength(0)||a.GetLength(1)!=b.GetLength(1))return false;
        for(int x=0;x<a.GetLength(0);x++)for(int y=0;y<a.GetLength(1);y++)if(a[x,y]!=b[x,y])return false;
        return true;
    }
    public static Point Choose(int[,] board,int side,int[,] previous){
        int n=board.GetLength(0);double best=double.NegativeInfinity;Point answer=new Point(-1,-1);
        for(int x=0;x<n;x++)for(int y=0;y<n;y++){
            if(board[x,y]!=0)continue;
            int[,] b=(int[,])board.Clone();b[x,y]=side;
            int taken=0,enemy=0,friendly=0,saved=0;
            var checkedFriendly=new HashSet<Point>();
            for(int d=0;d<4;d++){
                int i=x+dx[d],j=y+dy[d];if(!Inside(n,i,j))continue;
                int libs;Point q=new Point(i,j);
                if(b[i,j]==side){
                    friendly++;
                    if(!checkedFriendly.Contains(q)){
                        var ally=Group(board,q,out libs);checkedFriendly.UnionWith(ally);
                        if(libs==1)saved+=ally.Count;
                    }
                }
                if(b[i,j]!=3-side)continue;
                enemy++;var group=Group(b,q,out libs);
                if(libs==0)foreach(var stone in group){b[stone.X,stone.Y]=0;taken++;}
            }
            int own;var chain=Group(b,new Point(x,y),out own);
            if(own==0||Same(b,previous))continue;
            int edge=Math.Min(Math.Min(x,n-1-x),Math.Min(y,n-1-y));
            int star=n==9?2:3;
            int starDistance=Math.Min(Math.Abs(x-star),Math.Abs(n-1-star-x))+Math.Min(Math.Abs(y-star),Math.Abs(n-1-star-y));
            double value=25*taken+(own>1?17*saved:0)+Math.Min(own,5)+enemy*1.5-friendly*.5
                -Math.Abs(edge-star)*1.3-.25*starDistance-(own==1?15*chain.Count:0);
            if(friendly+(!Inside(n,x-1,y)?1:0)+(!Inside(n,x+1,y)?1:0)+(!Inside(n,x,y-1)?1:0)+(!Inside(n,x,y+1)?1:0)==4 && taken==0)value-=90;
            if(value>best){best=value;answer=new Point(x,y);}
        }
        return answer;
    }
}

// Positive pieces are red. Canonical coordinates put red at the bottom.
static class Xiangqi {
    public const string Initial="rnbakabnr/9/1c5c1/p1p1p1p1p/9/9/P1P1P1P1P/1C5C1/9/RNBAKABNR";
    public struct Move {public Point from,to;}
    static readonly int[] values={0,10000,22,23,47,100,52,12};
    public static string ToFen(int[,] b,int side){
        var sb=new StringBuilder();
        for(int y=0;y<10;y++){
            int empty=0;
            for(int x=0;x<9;x++){
                int v=b[x,y];
                if(v==0){empty++;continue;}
                if(empty>0){sb.Append(empty);empty=0;}
                char c="kabnrcp"[Math.Abs(v)-1];
                sb.Append(v>0?char.ToUpperInvariant(c):c);
            }
            if(empty>0)sb.Append(empty);
            if(y<9)sb.Append('/');
        }
        sb.Append(side==1?" w":" b");sb.Append(" - - 0 1");
        return sb.ToString();
    }
    public static int[,] Parse(string fen){
        var rows=fen.Split('/');if(rows.Length!=10)throw new FormatException();
        int[,] b=new int[9,10];int red=0,black=0;
        for(int y=0;y<10;y++){int x=0;foreach(char c in rows[y]){
            if(c>='1'&&c<='9'){x+=c-'0';continue;}
            char letter=char.ToLowerInvariant(c);if(letter=='h')letter='n';if(letter=='e')letter='b';
            int type="kabnrcp".IndexOf(letter)+1;
            if(type==0||x>=9)throw new FormatException();
            int side=char.IsUpper(c)?1:-1;b[x++,y]=side*type;
            if(type==1){if(side==1)red++;else black++;}
        }if(x!=9)throw new FormatException();}
        if(red!=1||black!=1)throw new FormatException();return b;
    }
    public static bool Match(int[,] pieces,int[,] colours,bool flip){
        for(int x=0;x<9;x++)for(int y=0;y<10;y++)
            if(Math.Sign(pieces[x,y])!=colours[flip?8-x:x,flip?9-y:y])return false;
        return true;
    }
    static bool Pattern(int[,] b,int x,int y,int i,int j){
        int piece=b[x,y],s=Math.Sign(piece),dx=i-x,dy=j-y,u=Math.Abs(dx),v=Math.Abs(dy);
        if(s==0||Math.Sign(b[i,j])==s)return false;
        bool palace=i>=3&&i<=5&&(s==1?j>=7:j<=2);
        switch(Math.Abs(piece)){
        case 1: if(palace&&u+v==1)return true;
            if(b[i,j]!=-s || dx!=0)return false; break;
        case 2:return palace&&u==1&&v==1;
        case 3:return u==2&&v==2&&(s==1?j>=5:j<=4)&&b[x+dx/2,y+dy/2]==0;
        case 4:return u*v==2&&b[x+(u==2?dx/2:0),y+(v==2?dy/2:0)]==0;
        case 7:return (dx==0&&dy==-s)||(dy==0&&u==1&&(s==1?y<=4:y>=5));
        }
        if(dx!=0&&dy!=0)return false;
        int blocks=0,stepX=Math.Sign(dx),stepY=Math.Sign(dy);
        for(int a=x+stepX,c=y+stepY;a!=i||c!=j;a+=stepX,c+=stepY)if(b[a,c]!=0)blocks++;
        return blocks==(Math.Abs(piece)==6&&b[i,j]!=0?1:0);
    }
    static bool Safe(int[,] b,int s){
        int gx=-1,gy=-1;
        for(int x=3;x<=5;x++)for(int y=0;y<10;y++)if(b[x,y]==s){gx=x;gy=y;}
        if(gx<0)return false;
        for(int x=0;x<9;x++)for(int y=0;y<10;y++)
            if(Math.Sign(b[x,y])==-s&&Pattern(b,x,y,gx,gy))return false;
        return true;
    }
    public static List<Move> Legal(int[,] b,int s){
        var list=new List<Move>();
        for(int x=0;x<9;x++)for(int y=0;y<10;y++){
            int piece=b[x,y];if(Math.Sign(piece)!=s)continue;
            for(int i=0;i<9;i++)for(int j=0;j<10;j++){
                if(!Pattern(b,x,y,i,j))continue;
                int saved=b[i,j];b[i,j]=piece;b[x,y]=0;
                if(Safe(b,s))list.Add(new Move{from=new Point(x,y),to=new Point(i,j)});
                b[x,y]=piece;b[i,j]=saved;
            }
        }
        return list;
    }
    public static int[,] Apply(int[,] b,Move m){
        var copy=(int[,])b.Clone();copy[m.to.X,m.to.Y]=copy[m.from.X,m.from.Y];copy[m.from.X,m.from.Y]=0;return copy;
    }
    public static Move Best(int[,] b,int s,List<Move> moves){
        int best=int.MinValue;Move chosen=moves[0];
        foreach(var m in moves){
            int gain=values[Math.Abs(b[m.to.X,m.to.Y])]*10;
            var next=Apply(b,m);int risk=0;var replies=Legal(next,-s);
            foreach(var reply in replies)risk=Math.Max(risk,values[Math.Abs(next[reply.to.X,reply.to.Y])]*10);
            int score=gain-risk+4-Math.Abs(m.to.X-4)+(m.from.Y-m.to.Y)*s;
            if(replies.Count==0)score+=100000;
            if(score>best){best=score;chosen=m;}
        }
        return chosen;
    }
}
