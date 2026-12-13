using System;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

sealed class CardBanner : Form {
    public CardBanner(){
        StartPosition=FormStartPosition.Manual;FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;
        Opacity=.96;BackColor=Color.FromArgb(22,34,49);ForeColor=Color.White;Font=new Font("Microsoft YaHei UI",10);
        Padding=new Padding(10,5,10,5);Controls.Add(new Label{Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft});
    }
    protected override bool ShowWithoutActivation{get{return true;}}
    protected override CreateParams CreateParams{get{var p=base.CreateParams;p.ExStyle|=0x080800A0;return p;}}
    protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);Native.SetWindowDisplayAffinity(Handle,0x11);}
    public void Render(Point origin,Size area,string text){
        Bounds=new Rectangle(origin.X+8,origin.Y+8,Math.Min(610,area.Width-16),78);
        Controls[0].Text=text;if(!Visible)Show();
    }
}

sealed class CardParameters : Form {
    readonly TextBox hand=new TextBox(),table=new TextBox(),dead=new TextBox();
    readonly ComboBox role=new ComboBox(),owner=new ComboBox();
    readonly NumericUpDown next=new NumericUpDown(),previous=new NumericUpDown();
    public CardReadout Result;
    void Field(string name,Control control,int row){
        Controls.Add(new Label{Text=name,AutoSize=true,Left=14,Top=52+row*35});
        control.SetBounds(135,48+row*35,330,26);Controls.Add(control);
    }
    public CardParameters(CardReadout p){
        Text="斗地主 · 当前回合参数";ClientSize=new Size(482,352);TopMost=true;StartPosition=FormStartPosition.CenterScreen;
        Controls.Add(new Label{Text="按点数输入，如 334510JQKA2。小王用 X，大王用 Y。",AutoSize=true,Left=14,Top=15});
        Field("我的手牌",hand,0);hand.Text=p.Hand;
        Field("地主位置",role,1);role.DropDownStyle=ComboBoxStyle.DropDownList;role.Items.AddRange(new[]{"我","下家（右侧）","上家（左侧）"});role.SelectedIndex=p.Landlord;
        Field("当前要跟谁的牌",owner,2);owner.DropDownStyle=ComboBoxStyle.DropDownList;owner.Items.AddRange(new[]{"我领出","下家（右侧）","上家（左侧）"});owner.SelectedIndex=p.Owner;
        Field("要跟的牌",table,3);table.Text=p.Table;
        Field("下家剩余张数",next,4);Field("上家剩余张数",previous,5);next.Maximum=previous.Maximum=20;next.Value=p.Next;previous.Value=p.Previous;
        Field("其他已出牌（选填）",dead,6);dead.Text=p.Dead;
        var save=new Button{Text="按我的出牌回合估算",Left=295,Top=306,Width=170,Height=32};Controls.Add(save);
        save.Click+=(s,e)=>{
            var item=new CardReadout{Hand=hand.Text,Table=owner.SelectedIndex==0?"":table.Text,Dead=dead.Text,Landlord=role.SelectedIndex,
                Owner=owner.SelectedIndex,Next=(int)next.Value,Previous=(int)previous.Value,MyTurn=true};
            try{item.Position();Result=item;DialogResult=DialogResult.OK;}
            catch(FormatException ex){MessageBox.Show(this,ex.Message);}
        };
    }
}

sealed class LandlordAssistant : IDisposable {
    readonly CardBanner banner=new CardBanner();
    CardReadout latest=new CardReadout(),manual;
    Task<CardReadout> reading; Task<string> estimating;
    string manualBase,estimateKey="",previousRead="",summary="",readError="";
    DateTime nextScan;int streak,cardStreak;string lastCards="";
    public void Hide(){banner.Hide();}
    public void Reset(){
        Hide();manual=null;latest=new CardReadout();previousRead=estimateKey=summary=readError="";
        reading=null;estimating=null;streak=cardStreak=0;lastCards="";nextScan=DateTime.MinValue;
    }
    public void Edit(){
        using(var dialog=new CardParameters(manual??latest)){
            if(dialog.ShowDialog()!=DialogResult.OK)return;
            manual=dialog.Result;manualBase=latest.Key();estimateKey="";
        }
    }
    public void Render(Bitmap image,Point origin){
        if(reading!=null && reading.IsCompleted){
            try{
                latest=reading.GetAwaiter().GetResult();string key=latest.Key();
                string cards=String.Join("|",latest.Hand,latest.Table,latest.Owner,latest.MyTurn,latest.Lobby);
                cardStreak=cards==lastCards?cardStreak+1:1;lastCards=cards;
                streak=key==previousRead?streak+1:1;previousRead=key;
                if(manual!=null && key!=manualBase)manual=null;
                readError="";
            }catch(Exception ex){readError="OCR 读取失败 · "+ex.GetBaseException().Message;streak=cardStreak=0;}
            reading=null;
        }
        if(reading==null && DateTime.UtcNow>=nextScan){
            nextScan=DateTime.UtcNow.AddSeconds(1.1);
            double ratio=Math.Min(1,1500.0/Math.Max(image.Width,image.Height));
            var shot=new Bitmap(image,(int)(ratio*image.Width),(int)(ratio*image.Height));
            reading=Task.Run(async delegate{using(shot){return await LandlordVision.Read(shot);}});
        }
        var input=manual??latest;string text;
        try{
            if(manual==null && readError!="")throw new FormatException(readError);
            if(manual==null && streak<2)throw new FormatException("正在核对牌面");
            var pos=input.Position();string key=input.Key();
            if(estimating!=null && estimating.IsCompleted){
                try{summary=estimating.GetAwaiter().GetResult();}
                catch(Exception){summary="计算未完成，请重新校正参数";}estimating=null;
            }
            if(key!=estimateKey && estimating==null){
                estimateKey=key;summary="";estimating=Task.Run(()=>LandlordRules.Estimate(pos,64));
            }
            text=(manual==null?"自动识别":"手动快照")+" · "+(input.Landlord==0?"地主":"农民")+" · "+(input.Owner==0?"领出":"跟 "+input.Table)+
                " · 手牌 "+input.Hand+"\n"+(estimateKey==key && summary!=""?summary:"正在模拟本方胜率…");
        }catch(FormatException ex){
            if(manual==null && readError=="" && latest.Lobby)text="经典斗地主 · 游戏大厅或房间\n等待发牌";
            else if(manual==null && readError=="" && cardStreak>=2){
                try{text="经典斗地主 · "+input.Partial();}
                catch(FormatException){text="已读取手牌 "+input.Hand+" · 请核对桌面牌组";}
            }else text="经典斗地主 · "+ex.Message+"\n托盘 → 斗地主 · 校正当前回合参数";
        }
        banner.Render(origin,image.Size,text);
    }
    public void Dispose(){banner.Dispose();}
}
