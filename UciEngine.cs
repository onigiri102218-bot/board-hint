using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;

// Reads engine.ini next to the executable (or auto-detects engine\px0.exe,
// engine\lc0.exe and engine\Pikafish.exe) and drives it over UCI. A GPU engine
// such as px0/lc0 is used when available; Pikafish is the strong CPU option.
sealed class EngineSettings {
    public string Path="", Args="", Error="";
    public int ThinkMs=5000, MultiPv=5;
    public bool Enabled;
    public static EngineSettings Load(){
        var s=new EngineSettings();
        string dir=AppDomain.CurrentDomain.BaseDirectory;
        string ini=System.IO.Path.Combine(dir,"engine.ini");
        if(File.Exists(ini)){
            try{
                foreach(string raw in File.ReadAllLines(ini)){
                    string line=raw.Trim();if(line.Length==0||line.StartsWith("#"))continue;
                    int eq=line.IndexOf('=');if(eq<=0)continue;
                    string key=line.Substring(0,eq).Trim().ToLowerInvariant(),value=line.Substring(eq+1).Trim().Trim('"');
                    if(key=="path")s.Path=value;
                    else if(key=="args")s.Args=value;
                    else if(key=="think")int.TryParse(value,out s.ThinkMs);
                    else if(key=="multipv")int.TryParse(value,out s.MultiPv);
                }
            }catch(Exception ex){s.Error="engine.ini: "+ex.Message;}
        }
        if(s.ThinkMs<100)s.ThinkMs=100;if(s.MultiPv<1)s.MultiPv=1;if(s.MultiPv>8)s.MultiPv=8;
        if(string.IsNullOrEmpty(s.Path)){
            string[] names={"engine\\px0.exe","engine\\lc0.exe","engine\\px0\\px0.exe","engine\\px0\\lc0.exe","engine\\Pikafish.exe","engine\\pikafish.exe"};
            foreach(string name in names){
                string p=System.IO.Path.Combine(dir,name);
                if(!File.Exists(p))continue;
                s.Path=p;
                if(name.IndexOf("lc0",StringComparison.OrdinalIgnoreCase)>=0||name.IndexOf("px0",StringComparison.OrdinalIgnoreCase)>=0){
                    string weights=FindWeights(System.IO.Path.GetDirectoryName(p));
                    if(weights!=null)s.Args="--weights=\""+weights+"\"";
                }
                break;
            }
        }
        s.Enabled=s.Path.Length>0&&File.Exists(s.Path);
        if(!s.Enabled&&s.Error.Length==0)s.Error="未找到外部引擎（engine.ini 或 engine\\px0.exe）";
        return s;
    }
    static string FindWeights(string dir){
        if(dir==null)return null;
        string[] masks={"*.onnx","*.pb.gz","*.gz"};
        foreach(string mask in masks){
            try{var files=Directory.GetFiles(dir,mask);if(files.Length>0)return files[0];}catch{}
        }
        return null;
    }
}
sealed class UciEngine : IDisposable {
    readonly EngineSettings settings;
    Process process; StreamWriter input; StreamReader output;
    BlockingCollection<string> lines; Thread reader;
    public string Name="UCI";
    public string Error="";
    public bool Dead;
    public UciEngine(EngineSettings s){settings=s;}
    bool Write(string line){
        if(Dead||input==null)return false;
        try{input.WriteLine(line);input.Flush();return true;}
        catch(Exception ex){Error=ex.Message;Dead=true;return false;}
    }
    string Read(int timeoutMs){
        if(Dead||lines==null)return null;
        string line;
        try{if(lines.TryTake(out line,Math.Max(1,timeoutMs)))return line;}
        catch(Exception ex){Error=ex.Message;Dead=true;KillProcess();return null;}
        Error="引擎响应超时";Dead=true;KillProcess();return null;
    }
    void KillProcess(){
        try{if(process!=null&&!process.HasExited)process.Kill();}catch{}
    }
    public bool IsWarmedUp { get { return process!=null&&!Dead&&warmed; } }
    volatile bool warming,warmed;
    readonly object startLock=new object();
    public void WarmupAsync(){
        if(warmed||warming||Dead)return;
        warming=true;
        var t=new Thread(delegate(){
            try{Start();}catch{}
            finally{warming=false;}
        });
        t.IsBackground=true;t.Name="uci-warmup";t.Start();
    }
    public bool Start(){
        if(Dead)return false;
        if(warmed&&process!=null)return true;
        lock(startLock){
        if(Dead)return false;
        if(warmed&&process!=null)return true;
        try{
            var info=new ProcessStartInfo();
            info.FileName=settings.Path;info.Arguments=settings.Args;
            info.WorkingDirectory=System.IO.Path.GetDirectoryName(settings.Path);
            info.UseShellExecute=false;info.CreateNoWindow=true;
            info.RedirectStandardInput=true;info.RedirectStandardOutput=true;info.RedirectStandardError=true;
            process=new Process();process.StartInfo=info;process.Start();
            process.ErrorDataReceived+=delegate(object sender,DataReceivedEventArgs e){};
            process.BeginErrorReadLine();
            input=process.StandardInput;output=process.StandardOutput;
            lines=new BlockingCollection<string>();
            reader=new Thread(delegate(){
                try{string line;while((line=output.ReadLine())!=null)lines.Add(line);}catch{}
            });
            reader.IsBackground=true;reader.Name="uci-reader";reader.Start();
            // The .NET console input encoding starts with a UTF-8 BOM. Send a
            // throwaway blank command so the BOM is consumed before "uci".
            input.WriteLine("");input.Flush();
            if(!Write("uci"))return false;
            var watch=Stopwatch.StartNew();bool uciok=false;
            while(watch.ElapsedMilliseconds<20000){
                string line=Read(20000-(int)watch.ElapsedMilliseconds);
                if(line==null)return false;
                if(line.StartsWith("id name "))Name=line.Substring(8).Trim();
                if(line=="uciok"){uciok=true;break;}
            }
            if(!uciok){Dead=true;Error="引擎未完成 UCI 握手";KillProcess();return false;}
            Write("setoption name MultiPV value "+settings.MultiPv);
            Write("setoption name Threads value 2");
            Write("setoption name MinibatchSize value 16");
            Write("setoption name MaxPrefetch value 64");
            Write("setoption name Hash value 256");
            Write("setoption name VerboseMoveStats value true");
            Write("isready");
            while(true){
                string line=Read(20000);
                if(line==null)return false;
                if(line=="readyok")break;
            }
            warmed=!Dead;
            return warmed;
        }catch(Exception ex){Error=ex.Message;Dead=true;KillProcess();return false;}
        }
    }
    public Analysis Analyze(string fen,int timeMs,int multipv){
        if(!Start())return null;
        if(!Write("position fen "+fen))return null;
        int moveTime=Math.Max(50,Math.Min(8000,timeMs));
        if(!Write("go movetime "+moveTime))return null;
        var infos=new Dictionary<int,Info>();
        var policy=new Dictionary<string,double>();
        var visits=new Dictionary<string,double>();
        var watch=Stopwatch.StartNew();
        int bestDepth=0;long bestNodes=0;
        string bestMoveUci=null;bool bestmove=false;
        int budget=moveTime+1200;
        while(!bestmove&&!Dead&&watch.ElapsedMilliseconds<budget){
            string line=Read(budget-(int)watch.ElapsedMilliseconds);
            if(line==null)break;
            if(line.StartsWith("bestmove")){
                var parts=line.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);
                if(parts.Length>1&&parts[1]!="(none)")bestMoveUci=parts[1];
                bestmove=true;break;
            }
            if(!line.StartsWith("info "))continue;
            if(line.StartsWith("info string ")){ParseStringStats(line,policy,visits);continue;}
            Info info=ParseInfo(line);
            if(info==null||info.Pv.Count==0)continue;
            if(info.Depth>bestDepth)bestDepth=info.Depth;
            if(info.Nodes>bestNodes)bestNodes=info.Nodes;
            infos[info.MultiPv]=info;
        }
        if(infos.Count==0)return null;
        var ext=new Dictionary<string,Ext>();
        foreach(var info in infos.Values){
            Point from,to;string uci=info.Pv[0];
            if(!UciMove(uci,out from,out to))continue;
            Ext e;if(!ext.TryGetValue(uci,out e)){e=new Ext();e.Uci=uci;e.From=from;e.To=to;ext[uci]=e;}
            e.Cp=info.Score;
        }
        foreach(var pair in policy){Point from,to;if(!UciMove(pair.Key,out from,out to))continue;
            Ext e;if(!ext.TryGetValue(pair.Key,out e)){e=new Ext();e.Uci=pair.Key;e.From=from;e.To=to;ext[pair.Key]=e;}
            e.Policy=pair.Value;}
        foreach(var pair in visits){Point from,to;if(!UciMove(pair.Key,out from,out to))continue;
            Ext e;if(!ext.TryGetValue(pair.Key,out e)){e=new Ext();e.Uci=pair.Key;e.From=from;e.To=to;ext[pair.Key]=e;}
            e.Visits=pair.Value;}
        var list=new List<Ext>(ext.Values);
        list.Sort(delegate(Ext a,Ext b){
            if(a.Visits!=b.Visits)return b.Visits.CompareTo(a.Visits);
            if(a.Policy!=b.Policy)return b.Policy.CompareTo(a.Policy);
            return b.Cp.CompareTo(a.Cp);
        });
        int top=Math.Min(Math.Max(1,multipv),list.Count);
        var chosen=list.GetRange(0,top);
        Ext best=null;
        if(bestMoveUci!=null)ext.TryGetValue(bestMoveUci,out best);
        if(best!=null){
            if(!chosen.Contains(best)){
                if(chosen.Count>=top&&chosen.Count>0)chosen.RemoveAt(chosen.Count-1);
                chosen.Insert(0,best);
            }else{chosen.Remove(best);chosen.Insert(0,best);}
            if(best.Cp==0&&chosen.Count>1)best.Cp=chosen[1].Cp;
        }
        var result=new Analysis();result.External=true;result.Engine=Name;
        result.Depth=bestDepth;result.Nodes=bestNodes;result.ElapsedMs=watch.ElapsedMilliseconds;
        foreach(var e in chosen){
            var c=new Candidate();c.Move=new Xiangqi.Move{from=e.From,to=e.To};c.Cp=e.Cp;
            result.Candidates.Add(c);
        }
        bool allVisits=result.Candidates.Count>0;double visitSum=0;
        foreach(var e in chosen){if(e.Visits<=0){allVisits=false;break;}visitSum+=e.Visits;}
        bool allPolicy=result.Candidates.Count>0;double policySum=0;
        foreach(var e in chosen){if(e.Policy<=0){allPolicy=false;break;}policySum+=e.Policy;}
        if(allVisits){
            for(int i=0;i<chosen.Count;i++)result.Candidates[i].Probability=chosen[i].Visits/visitSum;
            result.Kind="访问次数";
        }else if(allPolicy){
            for(int i=0;i<chosen.Count;i++)result.Candidates[i].Probability=chosen[i].Policy/policySum;
            result.Kind="策略先验";
        }else{
            int bestCp=result.Candidates[0].Cp;double sum=0;
            var weights=new double[result.Candidates.Count];
            for(int i=0;i<result.Candidates.Count;i++){weights[i]=Math.Exp((result.Candidates[i].Cp-bestCp)/120.0);sum+=weights[i];}
            for(int i=0;i<result.Candidates.Count;i++)result.Candidates[i].Probability=weights[i]/sum;
            result.Kind="搜索评分";
        }
        result.Mate=result.Candidates[0].Cp>=ChessEngine.MateScore-500;
        return result;
    }
    sealed class Ext {public string Uci;public Point From,To;public int Cp;public double Policy,Visits;}
    void ParseStringStats(string line,Dictionary<string,double> policy,Dictionary<string,double> visits){
        string rest=line.Substring(12).Trim();
        string[] parts=rest.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);
        string move=null;
        foreach(string part in parts){if(IsUciMove(part)){move=part;break;}}
        if(move==null)return;
        int p=line.IndexOf("P:",StringComparison.OrdinalIgnoreCase);
        if(p>=0){
            int end=line.IndexOf('%',p);
            if(end>p){double value;if(double.TryParse(line.Substring(p+2,end-p-2).Trim(),NumberStyles.Float,CultureInfo.InvariantCulture,out value))policy[move]=value/100.0;}
        }
        int n=line.IndexOf("N:",StringComparison.OrdinalIgnoreCase);
        if(n>=0){
            int start=n+2;
            while(start<line.Length&&(line[start]==' '||line[start]=='\t'))start++;
            int end=start;
            while(end<line.Length&&(char.IsDigit(line[end])||line[end]=='.'))end++;
            if(end>start){double value;if(double.TryParse(line.Substring(start,end-start),NumberStyles.Float,CultureInfo.InvariantCulture,out value))visits[move]=value;}
        }
    }
    sealed class Info {
        public int MultiPv=1,Depth,Score;
        public long Nodes;
        public List<string> Pv=new List<string>();
    }
    static Info ParseInfo(string line){
        var info=new Info();string[] parts=line.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);
        for(int i=1;i<parts.Length;i++){
            string token=parts[i];
            if(token=="multipv"&&i+1<parts.Length){int.TryParse(parts[++i],out info.MultiPv);}
            else if(token=="depth"&&i+1<parts.Length){int.TryParse(parts[++i],out info.Depth);}
            else if(token=="nodes"&&i+1<parts.Length){long.TryParse(parts[++i],out info.Nodes);}
            else if(token=="score"&&i+2<parts.Length){
                string kind=parts[++i];int value;int.TryParse(parts[++i],out value);
                info.Score=kind=="mate"?(value>0?ChessEngine.MateScore-value*10:-ChessEngine.MateScore-value*10):value;
            }else if(token=="pv"){
                for(int j=i+1;j<parts.Length;j++)if(IsUciMove(parts[j]))info.Pv.Add(parts[j]);
                break;
            }
        }
        return info;
    }
    static bool IsUciMove(string s){
        if(s==null||s.Length<4||s.Length>5)return false;
        if(s[0]<'a'||s[0]>'i'||s[2]<'a'||s[2]>'i')return false;
        return s[1]>='0'&&s[1]<='9'&&s[3]>='0'&&s[3]<='9';
    }
    public static bool UciMove(string s,out Point from,out Point to){
        from=Point.Empty;to=Point.Empty;
        if(!IsUciMove(s))return false;
        from=new Point(s[0]-'a',9-(s[1]-'0'));to=new Point(s[2]-'a',9-(s[3]-'0'));
        return from.X>=0&&from.X<9&&from.Y>=0&&from.Y<10&&to.X>=0&&to.X<9&&to.Y>=0&&to.Y<10;
    }
    public void Dispose(){
        if(process==null)return;
        try{if(!Dead)Write("quit");if(!process.WaitForExit(400))process.Kill();}catch{}
        try{process.Dispose();}catch{}
        process=null;input=null;output=null;Dead=true;
    }
}
