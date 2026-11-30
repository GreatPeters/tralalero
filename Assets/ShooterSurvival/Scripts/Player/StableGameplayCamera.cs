using UnityEngine;

/// <summary>Follow route yaw and height without inheriting the shark's slope pitch or animation.</summary>
[DisallowMultipleComponent]
public sealed class StableGameplayCamera : MonoBehaviour
{
    public Transform target;
    public Vector3 yawRelativeOffset;
    public Quaternion yawRelativeRotation = Quaternion.identity;
    private float height, heightVelocity;
    private Vector3 lastTarget;
    private Camera gameplayLens;
    private float outsideFov;
    private bool tunnelLensOwned;
    private void RestoreTunnelLens()
    {
        if(tunnelLensOwned&&gameplayLens)gameplayLens.fieldOfView=outsideFov;
        tunnelLensOwned=false;
    }
    private void OnDisable()=>RestoreTunnelLens();

    public void Configure(Transform player)
    {
        RestoreTunnelLens();
        target = player;
        var yaw = Quaternion.Euler(0, player.eulerAngles.y, 0);
        yawRelativeOffset = Quaternion.Inverse(yaw) * (transform.position - player.position);
        yawRelativeRotation = Quaternion.Inverse(yaw) * transform.rotation;
        height = transform.position.y;
        heightVelocity = 0;
        lastTarget = player.position;
    }
    private void OnEnable()
    {
        height = transform.position.y;
        if (target != null) lastTarget = target.position;
        heightVelocity = 0;
    }
    // An explicitly authored camera-mode change must not glide through floor geometry.
    // Ordinary height changes keep their existing smoothing in LateUpdate.
    public void SnapToTarget()
    {
        if (target == null) return;
        var yaw = Quaternion.Euler(0, target.eulerAngles.y, 0);
        var position = target.position + yaw * yawRelativeOffset;
        height = position.y; heightVelocity = 0; lastTarget = target.position;
        transform.SetPositionAndRotation(position, yaw * yawRelativeRotation);
    }
    private void LateUpdate()
    {
        if (target == null) {RestoreTunnelLens();return;}
        var yaw = Quaternion.Euler(0, target.eulerAngles.y, 0);
        var chapter=HighwayChapter2Controller.Active;
        float flight=chapter && chapter.Running && chapter.Player && chapter.Player.transform==target && chapter.Route
            ? HighwayChapter2Revision.FlightCameraWeight(chapter.Route.Distance) : 0f;
        if(chapter && chapter.Running && chapter.Player && chapter.Player.transform==target)
            flight=Mathf.Max(flight,.95f*chapter.RainLogVisibility);
        // Open the opposite deck in portrait without hiding the shark's far edge lane.
        var offset=yawRelativeOffset+new Vector3(-2.9f,1.55f,-1.25f)*flight;
        float tunnel=chapter&&chapter.Running&&chapter.Route&&chapter.Player&&chapter.Player.transform==target
            ? HighwayChapter2Revision.TunnelCameraWeight(chapter.Route.Distance) : 0f;
        float tunnelYaw=-2.5f;
        if(tunnel>0f)
        {
            chapter.Route.Sample(chapter.Route.Distance,false,out var deck,out var forward);
            float lane=Vector3.Dot(target.position-deck,Vector3.Cross(Vector3.up,forward));
            float right=Mathf.Clamp(.65f+lane*.72f,-3f,3.7f)-lane;
            tunnelYaw+=Mathf.Clamp(lane,-4.4f,4.4f)*.35f;
            offset=Vector3.Lerp(offset,new Vector3(right,12.6f,-18.5f),tunnel);
            if(!gameplayLens)gameplayLens=GetComponent<Camera>();
            if(gameplayLens)
            {
                if(!tunnelLensOwned){outsideFov=gameplayLens.fieldOfView;tunnelLensOwned=true;}
                // Focal scaling, not a fixed FOV; maintain the scene's lens outside.
                float half=outsideFov*Mathf.Deg2Rad*.5f;
                gameplayLens.fieldOfView=2f*Mathf.Atan(Mathf.Tan(half)/Mathf.Lerp(1f,1.03f,tunnel))*Mathf.Rad2Deg;
            }
        }
        else RestoreTunnelLens();
        var position = target.position + yaw * offset;
        if ((target.position - lastTarget).sqrMagnitude > 225f) { height = position.y; heightVelocity = 0; }
        else height = Mathf.SmoothDamp(height, position.y, ref heightVelocity, .14f, Mathf.Infinity, Time.deltaTime);
        lastTarget = target.position;
        position.y = height;
        transform.SetPositionAndRotation(position, yaw * Quaternion.Euler(0,-4f*flight,0) * Quaternion.Slerp(yawRelativeRotation,Quaternion.Euler(24f,tunnelYaw,0f),tunnel));
    }
}


