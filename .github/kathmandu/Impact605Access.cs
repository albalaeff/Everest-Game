#if DEBUG
using Godot;
namespace Everest.Kathmandu;
public partial class ExpeditionCar
{
    internal readonly System.Collections.Generic.List<(int layer,Vector3 point,float speed,bool heavy)> Qa605Events=[];
    internal void Qa605Bind()
    {
#if QA605_CANDIDATE
        if(_scuffs==null)throw new System.InvalidOperationException("actual scuff observer missing");
        var error=_scuffs.Connect("marked",Callable.From<int,Vector3,float,bool>((layer,point,speed,heavy)=>{
            Qa605Events.Add((layer,point,speed,heavy));
            GD.Print($"IMPACT605 SIGNAL {layer} {point} {speed:R} {heavy}");
        }));
        if(error!=Error.Ok)throw new System.InvalidOperationException("native scuff signal not connected");
#endif
    }
}
#endif
