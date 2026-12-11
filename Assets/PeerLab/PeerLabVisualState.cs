using UnityEngine;

// Display-only data. Coordinates and radii are in the original standardized metric.
public sealed class PeerLabVisualPoint
{
    public string code;
    public Vector3 position;
    public bool included;
    public int ticket, orders, profit;
}

public sealed class PeerLabVisualState
{
    public PeerLabVisualPoint[] points;
    public int step;
    public float radius, highRadius;
    public bool highEnabled, adjustingHigh;
    public string homeCode = "왕가네";
    public string highCode = "S09";
    public string selectedCode, pairA, pairB, recommendedCode;
    public int memberCount, totalPeers, averageTicket;
    public float orderSharePercent;
    public string changeText, statusText;
}
