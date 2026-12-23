using System;
using System.Drawing;
using System.Windows.Forms;
using System.Threading;
namespace GalaxyCoop {
    class Pilot:Form {
        TextBox ip=new TextBox(), password=new TextBox();
        Button join=new Button(),fit=new Button();
        Label info=new Label(),legend=new Label();
        PictureBox board=new PictureBox();
        Frame frame;
        ComboBox worlds=new ComboBox(),tools=new ComboBox();
        bool syncing;
        int desired=-1;
        readonly string[] actions={"DIG","CANCEL","LADDER","TILE","REMOVE"};
        bool online,busy;
        int gen,ox,oy,scale;
        string selection="",message="";
        readonly Brush[] colors={Brushes.MidnightBlue,Brushes.SteelBlue,Brushes.Peru,Brushes.Gold,Brushes.LightGray,Brushes.Aqua,Brushes.LightGreen,Brushes.LimeGreen,Brushes.OrangeRed,Brushes.White,Brushes.Magenta};
        Pilot(){
            Text="ONI Galaxy Together   /   CO-OP   0.0.3";
            ClientSize=new Size(900,720);MinimumSize=new Size(830,540);
            BackColor=Color.FromArgb(15,28,45);ForeColor=Color.White;
            Font=new Font("Microsoft YaHei UI",10);
            ip.SetBounds(16,16,165,30);ip.Text="127.0.0.1";
            password.SetBounds(192,16,300,30);password.UseSystemPasswordChar=true;
            join.SetBounds(508,13,126,32);join.Text="连接";
            fit.SetBounds(648,13,130,32);fit.Text="已探索区域";
            join.ForeColor=fit.ForeColor=Color.Black;join.BackColor=fit.BackColor=Color.White;
            info.SetBounds(16,54,790,28);info.Text="左栏填写房主 IPv4，右栏粘贴房间密钥。连接后选择工具，单击或拖动框选。";
            board.SetBounds(16,124,868,536);board.Anchor=AnchorStyles.Left|AnchorStyles.Top|AnchorStyles.Bottom|AnchorStyles.Right;
            legend.SetBounds(16,667,800,52);legend.Anchor=AnchorStyles.Left|AnchorStyles.Bottom;
            legend.Text="棕色 固体　金色 待挖　蓝色 空地　青色 液体　灰色 其他建筑　粉色 待拆\r\n浅绿 梯子蓝图　深绿 地砖蓝图　橙红 梯子　白色 地砖　黄点 复制人　右键取消任务";
            worlds.SetBounds(16,84,145,30);tools.SetBounds(175,84,290,30);
            worlds.DropDownStyle=tools.DropDownStyle=ComboBoxStyle.DropDownList;
            tools.Items.AddRange(new object[]{"挖掘","取消任务","建造梯子 · 自动选材","建造地砖 · 自动选材","拆除梯子或地砖"});
            tools.SelectedIndex=0;
            worlds.SelectionChangeCommitted+=delegate{
                if(syncing || !online || frame==null || worlds.SelectedIndex<0)return;
                queue.Clear();start=-1;desired=frame.Worlds[worlds.SelectedIndex];frame=null;selection=message="";
                gen++;busy=false;board.Invalidate();Poll(null);
            };
            Controls.Add(worlds);Controls.Add(tools);
            Controls.AddRange(new Control[]{ip,password,join,fit,info,board,legend});
            join.Click+=delegate{
                start=-1;queue.Clear();online=!online;desired=-1;worlds.Items.Clear();gen++;frame=null;message="";selection="";busy=false;
                ip.Enabled=password.Enabled=!online;
                join.Text=online?"断开":"连接";info.Text=online?"连接中…":"已断开";
                board.Invalidate();if(online) Poll(null);
            };
            board.Paint+=Draw;
            board.Resize+=delegate{board.Invalidate();};
            fit.Click+=delegate{full=!full;fit.Text=full?"完整星球":"已探索区域";board.Invalidate();};
            board.MouseDown+=BeginDrag;
            board.MouseMove+=MoveDrag;
            board.MouseUp+=EndDrag;
            KeyPreview=true;KeyDown+=delegate(object sender,KeyEventArgs e){
                if(e.KeyCode==Keys.Escape){queue.Clear();start=-1;board.Invalidate();}
            };
            var timer=new System.Windows.Forms.Timer{Interval=650};
            timer.Tick+=delegate{if(online&&!busy&&start<0) Poll(null);};timer.Start();
        }
        bool full;
        void Draw(object sender,PaintEventArgs e){
            if(frame==null)return;
            int w=frame.Width,h=frame.Height,x0=w,y0=h,x1=0,y1=0;
            for(int i=0;i<frame.Map.Length;i++) if(frame.Map[i]!=0){
                x0=Math.Min(x0,i%w);x1=Math.Max(x1,i%w);y0=Math.Min(y0,i/w);y1=Math.Max(y1,i/w);
            }
            if(full||x0>x1){x0=y0=0;x1=w-1;y1=h-1;}
            scale=Math.Max(1,Math.Min(board.Width/(x1-x0+3),board.Height/(y1-y0+3)));
            ox=(board.Width-(x1+x0+1)*scale)/2;oy=(board.Height+(y1+y0+1)*scale)/2;
            for(int i=0;i<frame.Map.Length;i++){
                int v=frame.Map[i];if(v==0||v>=colors.Length)continue;
                int s=scale>=7?scale-1:scale;
                e.Graphics.FillRectangle(colors[v],ox+i%w*scale,oy-(i/w+1)*scale,s,s);
            }
            if(start>=0 && end>=0){
                var box=Selection();
                e.Graphics.DrawRectangle(Pens.Yellow,ox+box.X*scale,oy-box.Bottom*scale,box.Width*scale,box.Height*scale);
            }
            foreach(int i in frame.People){
                int d=Math.Max(7,scale),px=ox+i%frame.Width*scale+(scale-d)/2,py=oy-(i/frame.Width+1)*scale+(scale-d)/2;
                e.Graphics.FillEllipse(Brushes.Yellow,px,py,d,d);e.Graphics.DrawEllipse(Pens.Black,px,py,d,d);
            }
        }
        readonly System.Collections.Generic.Queue<string> queue=new System.Collections.Generic.Queue<string>();
        int start=-1,end=-1;
        string dragAction;
        Rectangle Selection(){
            int w=frame.Width;
            return Rectangle.FromLTRB(Math.Min(start%w,end%w),Math.Min(start/w,end/w),
                Math.Max(start%w,end%w)+1,Math.Max(start/w,end/w)+1);
        }
        int Hit(MouseEventArgs e){
            if(frame==null||scale<1||e.X<ox||e.Y>=oy)return -1;
            int x=(e.X-ox)/scale,y=(oy-e.Y-1)/scale;
            return x>=frame.Width||y>=frame.Height?-1:y*frame.Width+x;
        }
        void BeginDrag(object sender,MouseEventArgs e){
            if(!online||busy||frame==null||(e.Button!=MouseButtons.Left && e.Button!=MouseButtons.Right))return;
            start=end=Hit(e);
            dragAction=e.Button==MouseButtons.Right?"CANCEL":actions[tools.SelectedIndex];
        }
        void MoveDrag(object sender,MouseEventArgs e){
            if(start>=0){end=Hit(e);board.Invalidate();}
        }
        void EndDrag(object sender,MouseEventArgs e){
            if(start<0 || frame==null)return;
            end=Hit(e);board.Invalidate();
            if(end<0){start=-1;return;}
            var box=Selection();start=-1;
            if(box.Width*box.Height>32){info.Text="单次最多框选 32 格";return;}
            string op=dragAction;
            for(int y=box.Y;y<box.Bottom;y++)for(int x=box.X;x<box.Right;x++){
                int i=y*frame.Width+x,value=frame.Map[i];
                if(op=="DIG" && value!=2 || op=="CANCEL" && value!=3 && value!=6 && value!=7 && value!=10 ||
                   op=="REMOVE" && value!=8 && value!=9 || (op=="LADDER"||op=="TILE") && value!=1)continue;
                queue.Enqueue(op+" "+frame.Session+" "+Guid.NewGuid().ToString("N")+" "+frame.World+" "+i+" "+value);
            }
            if(queue.Count==0){info.Text="此区域不适用当前工具";return;}
            selection=box.X+","+box.Y+"  共 "+queue.Count+" 格";info.Text="正在发送 "+selection;
            Poll(queue.Dequeue());
        }
        void Poll(string cmd){
            busy=true;
            int serial=gen,requested=desired;
            string a=ip.Text.Trim(),k=password.Text.Trim();
            ThreadPool.QueueUserWorkItem(delegate{
                Frame reply=null;
                try{reply=Wire.Query(a,k,cmd??("MAP "+requested));}catch(Exception){}
                try{BeginInvoke(new MethodInvoker(delegate{
                    if(serial!=gen)return;
                    busy=false;
                    if(reply==null){queue.Clear();frame=null;info.Text="无响应，正在重连。请确认房间已开启、地址和密钥正确。";message="";board.Invalidate();return;}
                    if(frame!=null&&frame.Session!=reply.Session){queue.Clear();message="New room";selection="";}
                    syncing=true;worlds.BeginUpdate();
                    if(worlds.Items.Count!=reply.Worlds.Length || frame==null || !System.Linq.Enumerable.SequenceEqual(frame.Worlds,reply.Worlds)){
                        worlds.Items.Clear();foreach(int world in reply.Worlds) worlds.Items.Add("星球 "+world);
                    }
                    worlds.SelectedIndex=Array.IndexOf(reply.Worlds,reply.World);worlds.EndUpdate();
                    syncing=false;desired=reply.World;
                    frame=reply;
                    if(cmd!=null)message=reply.Status=="PLACED"?"已下达挖掘":reply.Status=="BLUEPRINT"?"已放置蓝图":reply.Status=="CANCELLED"?"已发出取消":reply.Status=="QUEUED"?"已下达拆除":reply.Status=="STALE"?"地块已变化":reply.Status;
                    info.Text=(frame.Paused?"暂停":"LIVE")+"   复制人 "+frame.People.Length+"    "+frame.Width+" x "+frame.Height+"    "+message+" "+selection+"     |    拖动框选最多 32 格";
                    board.Invalidate();
                    if(queue.Count>0){
                        if(requested!=reply.World){queue.Clear();return;}
                        info.Text="队列剩余 "+queue.Count+" 格，Esc 停止";
                        Poll(queue.Dequeue());
                    }
                }));}catch(InvalidOperationException){}
            });
        }
        [STAThread] public static void Main(){Application.EnableVisualStyles();Application.Run(new Pilot());}
    }
}




