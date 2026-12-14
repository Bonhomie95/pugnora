using NUnit.Framework;
using UnityEngine;
using Pugnora.Game;

public class ModelProbe
{
    [Test] public void Probe()
    {
        var r = new BoxerRig("Boxer_M", "probe", Color.gray, Color.red, Color.red, Color.black);
        var b = new Bounds(); bool first = true;
        foreach (var rd in r.Go.GetComponentsInChildren<Renderer>()) { if (first) { b = rd.bounds; first = false; } else b.Encapsulate(rd.bounds); }
        var hips = r.Joint("Hips");
        Debug.Log($"PROBE bounds={b.size} center={b.center} goScale={r.Go.transform.localScale} goRot={r.Go.transform.localEulerAngles} hipsLocal={hips.localPosition} hipsLossy={hips.lossyScale} rootName={r.Joint("Root").name}");
    }
}
