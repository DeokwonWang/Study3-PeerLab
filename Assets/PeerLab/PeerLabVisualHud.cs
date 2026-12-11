using System.Collections.Generic;
using UnityEngine;

public sealed partial class PeerLabVisuals
{
    const float UiZ=1.95f, Left=.37f, Right=1.315f;
    const float InnerLeft=Left+.045f, InnerRight=Right-.045f;
    static readonly Color White=Color.white;
    sealed class PanelItem {public GameObject obj;public bool used;}
    readonly Dictionary<string,PanelItem> hudItems=new Dictionary<string,PanelItem>();
    readonly Dictionary<string,string> hudValues=new Dictionary<string,string>();
    readonly HashSet<string> visibleKeys=new HashSet<string>();

    // Reuse native text/geometry: controller-held radius changes must not allocate a new panel every frame.
    Transform HudBox(string id,float x,float y,float w,float h,Color c,float z=UiZ)
    {
        if(!hudItems.TryGetValue(id,out var cell)){
            var obj=Shape(id,PrimitiveType.Quad,fixedHud,Vector3.zero,Vector3.one,Paint(c));
            cell=new PanelItem{obj=obj};hudItems[id]=cell;
        }
        cell.used=true;cell.obj.SetActive(true);
        var t=cell.obj.transform;t.localPosition=new Vector3(x,y,z);t.localScale=new Vector3(w,h,1);
        cell.obj.GetComponent<Renderer>().sharedMaterial=Paint(c);return t;
    }
    Transform HudText(string id,string value,float x,float y,float h,Color color,float maxWidth=.82f,
                      TextAnchor anchor=TextAnchor.MiddleLeft,float z=UiZ-.008f)
    {
        // Noto's em includes ample ascender/descender space. Size for the printed Hangul glyph.
        h*=1.52f;
        string data=value+"|"+h.ToString()+"|"+maxWidth.ToString();
        if(!hudItems.TryGetValue(id,out var cell)){
            var t=Text(id,value,fixedHud,new Vector3(x,y,z),h,color,anchor,maxWidth);
            cell=new PanelItem{obj=t.gameObject};hudItems.Add(id,cell);hudValues[id]=data;
        }
        cell.obj.SetActive(true);cell.used=true;
        var mesh=cell.obj.GetComponent<TextMesh>();
        if(hudValues[id]!=data){
            mesh.text=value;
            var width=mesh.GetComponent<Renderer>().localBounds.size.x;
            float scale=h/fontUnit;if(maxWidth>0&&width>0)scale=Mathf.Min(scale,maxWidth/width);
            mesh.transform.localScale=Vector3.one*scale;hudValues[id]=data;
        }
        mesh.color=color;mesh.anchor=anchor;
        cell.obj.transform.localPosition=new Vector3(x,y,z);return cell.obj.transform;
    }
    void ButtonAt(string key,string label,float x,float y,float w,float h,bool active=false,bool quiet=false)
    {
        if(!visibleKeys.Add(key))return;
        string id="버튼 "+key;
        Color bg=active?Dark:quiet?Paper:White;
        HudBox(id+" 테두리",x,y,w,h,active?Dark:Edge,UiZ-.002f);
        var body=HudBox(id,x,y,w-.004f,h-.004f,bg,UiZ-.004f);
        HudText(id+" 이름",label,x,y,.029f,active?White:Dark,w-.024f,TextAnchor.MiddleCenter,UiZ-.009f);
        // Button hit tests use unscaled local dimensions and a unit transform.
        string hitName=id+" 대상";
        if(!hudItems.TryGetValue(hitName,out var cell)){
            cell=new PanelItem{obj=Holder(hitName,fixedHud,Vector3.zero).gameObject};hudItems[hitName]=cell;
        }
        cell.used=true;cell.obj.SetActive(true);cell.obj.transform.localPosition=body.localPosition;
        buttons.Add(new Button{key=key,width=w,height=h,transform=cell.obj.transform});
    }
    static string Value(int n)=>n.ToString("N0",System.Globalization.CultureInfo.InvariantCulture);
    static string Delta(int n)=>n>0?"+"+Value(n):n<0?"−"+Value(-n):"0";
    string Short(string s,int lim){if(string.IsNullOrEmpty(s))return "";return s.Length>lim?s.Substring(0,lim-1)+"…":s;}

    void BuildHud()
    {
        foreach(var item in hudItems.Values)item.used=false;
        visibleKeys.Clear();buttons.Clear();
        int step=Mathf.Clamp(current.step,0,3);
        // All positions are in metres. Text and controls remain spatially anchored when the user moves.
        HudText("제목",current.homeCode+" 점포 비교", -1.26f,2.095f,.072f,Dark,.90f);
        HudText("제목 설명","객단가 · 영업이익 · 하루 주문 수",-1.255f,2.024f,.031f,Muted,.94f);
        ButtonAt("capture","화면 저장",1.183f,2.07f,.258f,.085f);
        HudBox("상단선",.03f,1.958f,2.57f,.003f,Edge);
        HudText("장면","6.5."+ (step+1),-1.243f,1.902f,.030f,Muted,.20f);
        HudText("장면 제목",StepNames[step],-1.075f,1.902f,.047f,Dark,.67f);
        HudText("모의자료","모의 운영지표   /   "+current.totalPeers+"개 비교 점포",-1.244f,1.845f,.027f,Muted,.88f);
        float legendY=1.032f;
        HudBox("범례선1",-1.19f,legendY,.075f,.011f,Green,UiZ);
        HudText("범례1",current.homeCode+" 범위",-1.135f,legendY,.029f,Muted,.31f);
        float lx=-.77f;
        if(current.highEnabled){
            HudBox("범례선2",lx,legendY,.071f,.011f,Purple);
            HudText("범례2","고이익 범위",lx+.052f,legendY,.029f,Muted,.30f);
            lx+=.42f;
        }
        if(TryPair(out var a,out var b)){
            HudBox("범례선3",lx,legendY,.071f,.011f,Blue);
            HudText("범례3","두 점포 거리",lx+.052f,legendY,.029f,Muted,.38f);
        }
        HudBox("패널 테두리",(Left+Right)/2,1.47f,Right-Left+.005f,.888f,Edge,UiZ+.011f);
        HudBox("패널 바탕",(Left+Right)/2,1.47f,Right-Left,.883f,White,UiZ+.009f);
        HudText("집단 제목","비교집단",InnerLeft,1.858f,.040f,Dark,.35f);
        HudText("집단 설명","표준화 거리 기준",InnerRight,1.858f,.028f,Muted,.34f,TextAnchor.MiddleRight);
        HudText("점포 수",current.memberCount+"곳",InnerLeft,1.776f,.068f,Green,.30f);
        HudText("평균 객단가",current.memberCount>0?Value(current.averageTicket)+"원":"—",.814f,1.776f,.063f,Dark,.45f);
        HudText("점포 수 레이블","포함 점포",InnerLeft,1.719f,.027f,Muted,.25f);
        HudText("평균 레이블","집단 평균 객단가",.817f,1.719f,.027f,Muted,.45f);
        HudBox("패널 구분선",.847f,1.677f,.847f,.002f,Edge);
        string radiusName=(current.adjustingHigh?current.highCode:current.homeCode)+" 반경";
        HudText("반경 이름",radiusName,InnerLeft,1.615f,.032f,Muted,.26f);
        HudText("반경 수치",(current.adjustingHigh?current.highRadius:current.radius).ToString("0.00"),
                .682f,1.614f,.048f,current.adjustingHigh?Purple:Green,.20f);
        ButtonAt("radius-","−",1.074f,1.615f,.115f,.073f);
        ButtonAt("radius+","+",1.208f,1.615f,.115f,.073f);
        if(current.highEnabled)ButtonAt("target","조절 · "+(current.adjustingHigh?current.highCode:current.homeCode),.564f,1.522f,.304f,.071f);
        ButtonAt("toggleHigh",current.highEnabled?"고이익 조건 켬":"고이익 조건 끔",
                 current.highEnabled?.990f:.605f,1.522f,current.highEnabled?.515f:.38f,.071f,current.highEnabled);
        if(!current.highEnabled)
            HudText("추천","추천  "+(string.IsNullOrEmpty(current.recommendedCode)?"없음":current.recommendedCode),
                InnerRight,1.522f,.032f,Muted,.37f,TextAnchor.MiddleRight);
        HudBox("패널 구분선2",.847f,1.459f,.847f,.002f,Edge);
        if(points.TryGetValue(current.selectedCode??"",out var selected)){
            HudText("개별 이름","선택   "+selected.code,InnerLeft,1.404f,.041f,Blue,.39f);
            if(a!=null&&b!=null)HudText("쌍 거리",a.code+" ↔ "+b.code+"   "+Vector3.Distance(a.position,b.position).ToString("0.00"),InnerRight,1.403f,.031f,Blue,.51f,TextAnchor.MiddleRight);
            if(points.TryGetValue(current.homeCode,out var home)){
                float[] xx={InnerLeft,.698f,.98f};
                string[] cap={"객단가","주문 수 / 일","영업이익 / 일"};
                string[] val={Value(selected.ticket)+"원",selected.orders+"건",Value(selected.profit)+"원"};
                string[] diff={Delta(selected.ticket-home.ticket)+"원",Delta(selected.orders-home.orders)+"건",Delta(selected.profit-home.profit)+"원"};
                for(int i=0;i<3;i++){
                    HudText("개별 항목"+i,cap[i],xx[i],1.333f,.026f,Muted,.273f);
                    HudText("개별 값"+i,val[i],xx[i],1.277f,.038f,Dark,.269f);
                    HudText("개별 차이"+i,diff[i],xx[i],1.218f,.027f,Muted,.267f);
                }
                HudText("차이 설명","차이는 "+current.homeCode+" 대비",InnerLeft,1.155f,.025f,Muted,.45f);
            }
        }
        HudText("표본 비중","표본 주문 비중  "+current.orderSharePercent.ToString("0.0")+"%",InnerRight,1.155f,.026f,Muted,.41f,TextAnchor.MiddleRight);
        HudText("패널 상태",Short(!string.IsNullOrWhiteSpace(current.statusText)?current.statusText:current.changeText,39),
                InnerLeft,1.085f,.030f,Dark,.85f);
        // The scenario controls select an exact benchmark or loosen one radius, not an arbitrary simulation.
        float sx=-1.062f,sy=.919f;
        for(int i=0;i<4;i++)ButtonAt("step:"+i,(i+1)+"   "+StepNames[i],sx+i*.396f,sy,.376f,.084f,i==step);
        if(step==2){
            ButtonAt("high:2.00",current.highCode+"  2.00",.636f,sy,.398f,.084f);
            ButtonAt("high:2.70",current.highCode+"  2.70",1.067f,sy,.398f,.084f);
        }else if(step==3){
            ButtonAt("home:1.38","기준  1.38",.636f,sy,.398f,.084f);
            ButtonAt("home:1.41","확장  1.41",1.067f,sy,.398f,.084f);
        }else if(step==1){
            // Choose a pair directly by ray, or use the two focal comparators without searching for tiny points.
            ButtonAt("pick:"+current.homeCode,current.homeCode,.558f,sy,.255f,.084f);
            if(points.ContainsKey("S11"))ButtonAt("pick:S11","S11",.832f,sy,.244f,.084f);
            if(points.ContainsKey("S17"))ButtonAt("pick:S17","S17",1.108f,sy,.257f,.084f);
        }
        string hint=hudInXR?"트리거로 지목  ·  그립으로 반경 조절":
            string.IsNullOrEmpty(hudLinkNotice)?"점을 눌러 선택  ·  드래그로 회전  ·  휠로 확대":hudLinkNotice;
        HudText("조작 도움말",hint,
                -1.25f,.816f,.025f,Muted,1.02f);
        foreach(var v in hudItems.Values)if(!v.used)v.obj.SetActive(false);
    }
}
