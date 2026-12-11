using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

// Source is the same bundled store snapshot as the offline web lab. A store's
// public name is never needed to display or export a thesis figure.
public sealed class PeerLabModel
{
    [Serializable] sealed class Source { public string homeId, homeLabel; public Shop[] shops; }
    [Serializable] sealed class Shop { public string id; public bool candidate; public Values values; public int profit; }
    [Serializable] sealed class Values { public int orders, ticket; }
    public sealed class Store
    {
        public string Code;
        public int Ticket, Orders, Profit;
        public double X,Y,Z;
        public double Distance(Store other)
        {
            double dx=X-other.X, dy=Y-other.Y, dz=Z-other.Z;
            return Math.Sqrt(dx*dx+dy*dy+dz*dz);
        }
    }
    public readonly string Home;
    public readonly Store[] Stores;
    public readonly Store High;
    public readonly double InitialRadius;
    public readonly double RadiusLimit;
    readonly Dictionary<string,Store> byCode;
    public readonly int TotalOrders;
    public int Step { get; private set; }
    public double Radius { get; private set; }
    public double HighRadius { get; private set; }
    public bool HighEnabled { get; private set; }
    public bool AdjustingHigh { get; private set; }
    public string Selected { get; private set; }
    public string PairA { get; private set; }
    public string PairB { get; private set; }
    string lastPoint;
    public string Change { get; private set; }
    public Store[] Members { get; private set; }
    public Store Recommendation { get; private set; }
    public int MeanTicket { get; private set; }
    public double OrderShare { get; private set; }
    public double PairDistance => byCode[PairA].Distance(byCode[PairB]);

    public PeerLabModel(string json)
    {
        var source=JsonUtility.FromJson<Source>(json);
        if(source==null || source.shops==null)throw new FormatException("점포 자료의 shops 배열을 확인하세요.");
        var rows=source.shops.Where(r=>r!=null && !r.candidate).OrderBy(r=>r.id,StringComparer.Ordinal).ToArray();
        if(rows.Length<2 || rows.Any(r=>string.IsNullOrEmpty(r.id) || r.values==null)
           || rows.Select(r=>r.id).Distinct().Count()!=rows.Length)throw new FormatException("점포 자료의 식별자 또는 운영지표가 올바르지 않습니다.");
        var own=Array.Find(rows,r=>r.id==source.homeId);
        if(own==null)throw new FormatException("기준 점포를 찾지 못했습니다.");
        double sx=Scale(rows,r=>r.values.ticket),sy=Scale(rows,r=>r.profit),sz=Scale(rows,r=>r.values.orders);
        Home=string.IsNullOrWhiteSpace(source.homeLabel) ? "기준 점포" : source.homeLabel.Trim();
        if (Enumerable.Range(1,rows.Length-1).Any(i => Home == "S"+i.ToString("00",CultureInfo.InvariantCulture)))
            throw new FormatException("기준 점포 이름은 비교 점포 코드와 달라야 합니다.");
        int sequence=0;
        Stores=rows.Select(r=>new Store {
            Code=r==own?Home:"S"+(++sequence).ToString("00",CultureInfo.InvariantCulture),
            Ticket=r.values.ticket,Profit=r.profit,Orders=r.values.orders,
            X=((double)r.values.ticket-own.values.ticket)/sx, Y=((double)r.profit-own.profit)/sy,
            Z=((double)r.values.orders-own.values.orders)/sz
        }).ToArray();
        byCode=Stores.ToDictionary(r=>r.Code);
        var peers=Stores.Where(r=>r.Code!=Home).ToArray();
        High=peers.OrderByDescending(r=>r.Profit).ThenBy(r=>r.Code,StringComparer.Ordinal).First();
        var distances=peers.Select(r=>r.Distance(byCode[Home])).OrderBy(v=>v).ToArray();
        InitialRadius=distances[Math.Min(9,distances.Length-1)];
        RadiusLimit=Math.Max(3,Math.Ceiling(2*distances.Last()));
        TotalOrders=Stores.Sum(r=>r.Orders);
        Preset(0);
    }
    static double Scale(Shop[] rows,Func<Shop,double> value)
    {
        double mean=rows.Average(value);
        double sd=Math.Sqrt(rows.Average(r=>{double diff=value(r)-mean;return diff*diff;}));
        return sd==0?1:sd;
    }
    void Calculate(bool reportChange)
    {
        var old=Members??Array.Empty<Store>();
        Members=Stores.Where(r=>r.Code!=Home && r.Distance(byCode[Home])<=Radius+1e-8 &&
            (!HighEnabled || r.Distance(High)<=HighRadius+1e-8)).ToArray();
        Recommendation=Members.OrderByDescending(r=>r.Profit).ThenBy(r=>r.Code,StringComparer.Ordinal).FirstOrDefault();
        MeanTicket=Members.Length==0?0:(int)Math.Floor(Members.Average(r=>(double)r.Ticket)+0.5);
        OrderShare=TotalOrders==0?0:Members.Sum(r=>(double)r.Orders)*100/TotalOrders;
        if(reportChange){
            string added=string.Join(" · ",Members.Except(old).Select(r=>r.Code));
            string removed=string.Join(" · ",old.Except(Members).Select(r=>r.Code));
            Change=string.Join("   ",new[]{added.Length==0?"":"편입 "+added,removed.Length==0?"":"제외 "+removed}.Where(t=>t.Length>0));
            if(Change.Length==0)Change="비교집단 유지";
        }
    }
    void Preset(int value)
    {
        Step=Math.Max(0,Math.Min(3,value));
        Radius=Step==0 || Step==1?InitialRadius:Step==2?1.38:1.41;
        HighEnabled=Step==2;
        AdjustingHigh=HighEnabled;
        HighRadius=2;
        Calculate(false);
        string reference=Recommendation?.Code??High.Code;
        Selected=Step==2?High.Code:reference;
        PairA=Home;PairB=Selected;lastPoint=Home;
        Change=Step==2?"고이익 기준과 현재 점포의 공통 범위":"";
        if(Step==3){
            Radius=1.38;Calculate(false);Radius=1.41;Calculate(true);
        }
    }
    public bool Apply(string action)
    {
        if(string.IsNullOrEmpty(action))return false;
        if(action.StartsWith("pick:",StringComparison.Ordinal)){
            var code=action.Substring(5);
            if(!byCode.ContainsKey(code))return false;
            if(lastPoint!=code){PairA=lastPoint;PairB=code;}
            lastPoint=Selected=code;return true;
        }
        if(action.StartsWith("step:",StringComparison.Ordinal) && int.TryParse(action.Substring(5),out int i)){Preset(i);return true;}
        if(action=="prev" || action=="next"){Preset((Step+(action=="next"?1:3))%4);return true;}
        if(action=="reset" || action=="figure82"){Preset(0);return true;}
        if(action=="toggleHigh" || action=="overlap"){
            HighEnabled=action=="overlap" || !HighEnabled;AdjustingHigh=HighEnabled;Calculate(true);return true;
        }
        if(action=="target"){
            AdjustingHigh=!AdjustingHigh;
            if(AdjustingHigh && !HighEnabled){HighEnabled=true;Calculate(true);}
            return true;
        }
        if(action=="radius+" || action=="radius-"){
            double current=AdjustingHigh?HighRadius:Radius;
            return SetRadius(AdjustingHigh,(Math.Round(current*100,MidpointRounding.AwayFromZero)+(action=="radius+"?1:-1))/100);
        }
        bool high=action.StartsWith("high:",StringComparison.Ordinal);
        if((high || action.StartsWith("home:",StringComparison.Ordinal)) &&
            double.TryParse(action.Substring(5),NumberStyles.Float,CultureInfo.InvariantCulture,out double radius))return SetRadius(high,radius);
        return false;
    }
    bool SetRadius(bool high,double radius)
    {
        if(double.IsNaN(radius) || double.IsInfinity(radius))return false;
        var clipped=Math.Max(0,Math.Min(RadiusLimit,radius));
        AdjustingHigh=high;
        if(high){HighEnabled=true;HighRadius=clipped;}else Radius=clipped;
        Calculate(true);return true;
    }
    public PeerLabVisualState View(string status)
    {
        var members=new HashSet<Store>(Members);
        return new PeerLabVisualState {
            points=Stores.Select(r=>new PeerLabVisualPoint{code=r.Code,position=new Vector3((float)r.X,(float)r.Y,(float)r.Z),
                ticket=r.Ticket,orders=r.Orders,profit=r.Profit,included=members.Contains(r)}).ToArray(),
            step=Step,radius=(float)Radius,highRadius=(float)HighRadius,highEnabled=HighEnabled,adjustingHigh=AdjustingHigh,
            homeCode=Home,highCode=High.Code,selectedCode=Selected,pairA=PairA,pairB=PairB,recommendedCode=Recommendation?.Code??"",
            memberCount=Members.Length,totalPeers=Stores.Length-1,averageTicket=MeanTicket,orderSharePercent=(float)OrderShare,
            changeText=Change,statusText=status
        };
    }
    [Serializable] sealed class CaptureState
    {
        public string source, version, localTime, device, coordinateUnit, step, highCenter, selected, pairA, pairB, recommendation;
        public bool highEnabled;
        public double homeRadius,highRadius,pairDistance,orderSharePercent;
        public int memberCount, meanTicketWon,totalOrders;
        public bool hasMeanTicket;
        public string[] members;
    }
    public string CaptureInfo(string device)
    {
        return JsonUtility.ToJson(new CaptureState {
            source="osiria-study-demo.json",version=Application.version,localTime=DateTime.Now.ToString("o"),
            device=device,coordinateUnit="운영지표의 표준화 거리",step="6.5."+(Step+1),
            homeRadius=Radius,highRadius=HighRadius,highEnabled=HighEnabled,highCenter=High.Code,
            selected=Selected,pairA=PairA,pairB=PairB,pairDistance=PairDistance,
            memberCount=Members.Length,members=Members.Select(r=>r.Code).ToArray(),totalOrders=TotalOrders,
            hasMeanTicket=Members.Length>0,meanTicketWon=MeanTicket,orderSharePercent=OrderShare,recommendation=Recommendation?.Code??""
        },true);
    }
}
