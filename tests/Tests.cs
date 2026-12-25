using System; using System.Collections.Generic; using System.IO; using YoruAkari;
class Rec : IOutput {
  public Dictionary<string,int> Hw=new Dictionary<string,int>(), Veil=new Dictionary<string,int>();
  public void SetHardware(MonitorInfo m,int p){Hw[m.Key]=p;} public void SetVeil(MonitorInfo m,int p){Veil[m.Key]=p;} public Dictionary<string,int> K=new Dictionary<string,int>(); public void SetTemp(MonitorInfo m,int k){K[m.Key]=k;}
}
class T {
  static int bad; static void Is(object a,object b,string n){ bool ok=Equals(a,b); if(!ok)bad++; Console.WriteLine((ok?"ok   ":"FAIL ")+n+(ok?"":" got "+a+" want "+b)); }
  static List<MonitorInfo> Mons(bool subDdc,bool mainDdc=true,int mainB=70,int cin=80){ return new List<MonitorInfo>{
    new MonitorInfo{Key="M",Name="Main",Ddc=mainDdc,Brightness=mainB}, new MonitorInfo{Key="C",Name="Cintiq",Ddc=true,Brightness=cin,IsPenDisplay=true}, new MonitorInfo{Key="S",Name="Sub",Ddc=subDdc,Brightness=60}};}
  static int Main(){
    Rec o=new Rec(); Controller c=new Controller(Settings.Default(),o); c.SetMonitors(Mons(false));
    Is(o.Hw.Count,0,"起動時は本体に書き込まない");
    c.Apply(2,false); Is(o.Hw["M"],5,"寝る前 main"); Is(o.Hw["C"],40,"手動ならCintiqも半分"); Is(o.Veil["C"],0,"Cintiqに膜なし"); Is(o.Veil["S"],50,"DDCなしは膜"); Is(o.Hw.ContainsKey("S"),false,"DDCなしへ書かない");
    Is(c.OffReference().Count,1,"基準ずれ検出"); c.RestoreReference(); Is(o.Hw["C"],80,"基準へ戻す"); Is(o.Hw["M"],5,"他は変えない");
    c.S.Auto=true; o.Hw.Clear();
    Is(c.Tick(new DateTime(2026,12,25,23,29,0)),true,"初回適用"); Is(c.S.Active,1,"23:29は夜"); Is(o.Hw.ContainsKey("C"),false,"自動はCintiqに触らない");
    c.SetLevel(c.Monitors[0],50); Is(c.Tick(new DateTime(2026,12,25,23,29,50)),false,"手動変更は保持");
    Is(c.Tick(new DateTime(2026,12,25,23,30,0)),true,"23:30切替"); Is(c.S.Active,2,"寝る前"); Is(c.Tick(new DateTime(2026,12,26,2,0,0)),false,"日またぎで再適用しない");
    Is(c.Tick(new DateTime(2026,12,26,9,0,0)),true,"朝"); Is(c.S.Active,0,"昼"); Is(o.Hw.ContainsKey("C"),false,"やはりCintiqに触らない");
    c.S.LastSlot=""; c.RestoreReference(); c.Tick(new DateTime(2026,12,26,23,40,0)); Is(c.Modified(),false,"auto直後は変更扱いにしない"); c.SaveToPreset(2); Is(c.S.Presets[2].Levels["C"],40,"Cintiqの夜の値を上書きしない");
    c.SetLevel(c.Monitors[0],-30); Is(o.Hw["M"],0,"膜時は本体0"); Is(o.Veil["M"],30,"膜30"); c.SetLevel(c.Monitors[1],-30); Is(o.Veil["C"],0,"Cintiqは膜不可");
    c.SaveToPreset(2); Is(c.S.Presets[2].Levels["M"],-30,"保存"); Is(c.Modified(),false,"保存後は変更なし");
    string p=Path.Combine(Path.GetTempPath(),"ya-test/s.json"); c.S.Save(p); c.S.Save(p); Settings s2=Settings.Load(p); Is(s2.Presets[2].Levels["M"],-30,"読込"); Is(s2.Presets[1].Name,"夜の作業","日本語");
    Controller d=new Controller(s2,o); d.SetMonitors(Mons(true,false)); Is(d.Monitors[0].Ddc,true,"一時的な読取失敗は操作可のまま"); Is(d.S.Presets[0].Levels["S"],60,"DDC後付けで昼を作り直す");
    o.Hw.Clear(); d.SetMonitors(Mons(true,true,33)); Is(d.State(d.Monitors[0]).Level,33,"本体ボタンの変更に追従");
    File.WriteAllText(p,"{oops"); Is(Settings.Load(p).Presets.Count,3,"壊れた設定"); Is(File.Exists(p+".broken"),true,"退避");
    int m; Is(Schedule.TryParse("25:00",out m),false,"不正時刻"); Is(Schedule.TryParse("7:05",out m),true,"7:05"); Is(Schedule.Format(m),"07:05","整形");
    Rec w=new Rec(); Controller x=new Controller(Settings.Default(),w); x.SetMonitors(Mons(false)); x.Apply(2,false);
    Is(w.K["M"],3400,"寝る前3400K"); Is(w.K["C"],6500,"Cintiqは6500Kのまま"); x.SetTemp(x.Monitors[1],4000); Is(w.K["C"],6500,"Cintiqは手動でも不可"); Is(x.Modified(),false,"未変更");
    x.SetTemp(x.Monitors[0],5000); Is(x.Modified(),true,"色温度の変更検出"); x.SaveToPreset(2); x.Apply(0,false); Is(w.K["M"],6500,"昼6500"); x.Apply(2,true); Is(w.K["M"],5000,"保存した色温度");
    x.SetProtect(x.Monitors[0],true); Is(w.K["M"],6500,"守るで戻す");
    ushort[] id=Warmth.Identity(), warm=Warmth.Tint(id,3400); Is(Warmth.Same(id,Warmth.Tint(id,6500)),true,"6500は無変換"); int dev=0; for(int i=0;i<768;i++)dev=Math.Max(dev,id[i]-warm[i]); Is(dev<32768,true,"Windowsの制限内 "+dev); Is(warm[255],(ushort)65535,"赤は維持"); Is(Warmth.Same(id,Warmth.Unpack(Warmth.Pack(id))),true,"往復");
    File.WriteAllText(p,"{\"Presets\":[{\"Name\":\"a\",\"Time\":\"07:00\",\"Levels\":{\"M\":61}},{\"Name\":\"b\",\"Time\":\"19:00\",\"Levels\":{}},{\"Name\":\"c\",\"Time\":\"23:00\",\"Levels\":{}}],\"Monitors\":{\"M\":{\"Level\":61}}}"); Settings o1=Settings.Load(p); Is(o1.Monitors["M"].Temp,6500,"旧設定の色温度"); Is(o1.Presets[0].Levels["M"],61,"旧設定を引継ぎ");
    string J="{\"tag_name\":\"v1.2.10\",\"assets\":[{\"name\":\"YoruAkari.exe\",\"digest\":\"sha256:ab\",\"browser_download_url\":\"https://github.com/supaman4561/yoru-akari/releases/download/v1.2.10/YoruAkari.exe\"}]}";
    Is(Updater.Parse(J,new Version("1.2.9")).Version.ToString(),"1.2.10","新しい版を検出"); Is(Updater.Parse(J,new Version("1.2.10")),null,"同じ版は更新なし");
    bool threw=false; try{Updater.Parse(J.Replace("supaman4561","someone"),new Version("1.0.0"));}catch(InvalidDataException){threw=true;} Is(threw,true,"別の配布元は拒否");
    Is(Updater.Matches(new byte[0],"e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),true,"SHA256一致"); Is(Updater.Matches(new byte[1],"e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855"),false,"SHA256不一致");
    byte[] e=new byte[128]; e[57+18]=0xFC; System.Text.Encoding.ASCII.GetBytes("Cintiq 16\n   ").CopyTo(e,59+18); Is(DdcHardware.EdidName(e),"Cintiq 16","EDID名"); Is(DdcHardware.IsWacom("WAC105B","x"),true,"WAC判定");
    Console.WriteLine("failures: "+bad); return bad; }
}
