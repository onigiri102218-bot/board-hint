using System;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

sealed class EndgameEditor : Form {
    readonly int[,] pieces=new int[9,10];
    readonly Button[,] squares=new Button[9,10];
    readonly ComboBox brush=new ComboBox(),side=new ComboBox(),next=new ComboBox();
    static readonly string[] names={"空","帅","仕","相","马","车","炮","兵","将","士","象","马","车","炮","卒"};
    public string Position;
    public int ToPlay,MySide;

    public EndgameEditor(int[,] colours,int[,] tracked,bool flipped,int turn){
        Text="象棋残局指挥";StartPosition=FormStartPosition.CenterScreen;
        AutoScaleMode=AutoScaleMode.Dpi;ClientSize=new Size(556,461);FormBorderStyle=FormBorderStyle.FixedDialog;
        MaximizeBox=false;MinimizeBox=false;TopMost=true;
        Controls.Add(new Label{Text="按屏幕方向摆棋。“？”表示已识别颜色，请补上棋子名称。",AutoSize=true,Left=10,Top=10});
        for(int y=0;y<10;y++)for(int x=0;x<9;x++){
            int i=x,j=y;
            int val=tracked==null?0:tracked[flipped?8-x:x,flipped?9-y:y];
            if(colours!=null&&Math.Sign(val)!=colours[x,y])val=8*colours[x,y];
            pieces[x,y]=val;
            var cell=new Button{Left=10+x*39,Top=40+y*38+(y>=5?8:0),Width=39,Height=37,TabStop=false,BackColor=Color.Wheat};
            squares[x,y]=cell;Controls.Add(cell);PaintCell(x,y);
            cell.Click+=(s,e)=>{int index=brush.SelectedIndex;pieces[i,j]=index<=7?index:7-index;PaintCell(i,j);};
        }
        SetOptions(brush,62,"选棋子后点左侧位置");
        brush.Items.Add("清空该位置");
        for(int i=1;i<names.Length;i++)brush.Items.Add((i<=7?"红":"黑")+names[i]);
        brush.SelectedIndex=1;
        SetOptions(side,155,"我执");side.Items.AddRange(new[]{"红方","黑方"});side.SelectedIndex=flipped?1:0;
        SetOptions(next,226,"当前行棋方");next.Items.AddRange(new[]{"红方","黑方"});next.SelectedIndex=turn==2?1:0;
        var submit=new Button{Text="应用并提示",Left=379,Top=365,Width=155,Height=35};
        submit.Click+=(s,e)=>Save();Controls.Add(submit);
    }
    void SetOptions(ComboBox box,int top,string label){
        Controls.Add(new Label{Left=380,Top=top-23,AutoSize=true,Text=label});
        box.SetBounds(380,top,155,26);box.DropDownStyle=ComboBoxStyle.DropDownList;Controls.Add(box);
    }
    void PaintCell(int x,int y){
        int v=pieces[x,y],abs=Math.Abs(v);var cell=squares[x,y];
        cell.ForeColor=v>0?Color.Firebrick:Color.Black;
        cell.Text=abs==8?"？":v==0?"":names[v>0?v:7-v];
        cell.AccessibleName=String.Format("第{0}列第{1}行 {2}",x+1,y+1,cell.Text);
    }
    void Save(){
        bool flip=false;int red=0,black=0;
        for(int x=0;x<9;x++)for(int y=0;y<10;y++){
            int v=pieces[x,y];
            if(Math.Abs(v)==8){MessageBox.Show(this,"请先补全带问号的棋子。");return;}
            if(v==1){red++;flip=y<=2;}
            if(v==-1)black++;
        }
        if(red!=1||black!=1){MessageBox.Show(this,"棋盘上需要各有一个帅和将。");return;}
        var fen=new StringBuilder();
        for(int y=0;y<10;y++){
            if(y!=0)fen.Append('/');int empty=0;
            for(int x=0;x<9;x++){
                int v=pieces[flip?8-x:x,flip?9-y:y];
                if(v==0){empty++;continue;}
                if(Math.Abs(v)==1&&(x<3||x>5||(v==1?y<7:y>2))){MessageBox.Show(this,"请检查将帅是否在各自的九宫内。");return;}
                if(empty>0){fen.Append(empty);empty=0;}
                char c=" kabnrcp"[Math.Abs(v)];fen.Append(v>0?char.ToUpperInvariant(c):c);
            }
            if(empty>0)fen.Append(empty);
        }
        Position=fen.ToString();ToPlay=next.SelectedIndex+1;MySide=side.SelectedIndex+1;
        DialogResult=DialogResult.OK;
    }
}
