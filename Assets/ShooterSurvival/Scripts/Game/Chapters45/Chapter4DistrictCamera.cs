using UnityEngine;

[RequireComponent(typeof(Camera),typeof(StableGameplayCamera))]
[DefaultExecutionOrder(-60)]
public sealed class Chapter4DistrictCamera : MonoBehaviour
{
    public Chapter45Director director;
    private Camera lens;
    private StableGameplayCamera follow;
    private bool wasRunning;

    private void Awake() { lens=GetComponent<Camera>(); follow=GetComponent<StableGameplayCamera>(); }

    public static void Frame(float station, out Vector3 offset, out float pitch, out float fov)
    {
        float junction = Mathf.SmoothStep(0,1,Mathf.InverseLerp(475,535,station));
        float water = Mathf.SmoothStep(0,1,Mathf.InverseLerp(824,892,station));
        float plaza = Mathf.SmoothStep(0,1,Mathf.InverseLerp(1480,1550,station));
        float door = Mathf.SmoothStep(0,1,Mathf.InverseLerp(1730,1832,station));
        offset=Vector3.Lerp(new Vector3(0,14.1f,-13.8f),new Vector3(0,15.9f,-15.7f),junction);
        pitch=Mathf.Lerp(30,28.8f,junction); fov=Mathf.Lerp(51,49,junction);
        offset=Vector3.Lerp(offset,new Vector3(.38f,14.8f,-13.65f),water);pitch=Mathf.Lerp(pitch,32,water);fov=Mathf.Lerp(fov,53,water);
        offset=Vector3.Lerp(offset,new Vector3(0,14.1f,-14.9f),plaza);pitch=Mathf.Lerp(pitch,28,plaza);fov=Mathf.Lerp(fov,50,plaza);
        offset=Vector3.Lerp(offset,new Vector3(0,12.5f,-15.7f),door);pitch=Mathf.Lerp(pitch,25,door) + 1.35f;fov=Mathf.Lerp(fov,48.5f,door);
    }

    private void LateUpdate()
    {
        if (director==null || director.IsTransferring || (!director.Running && !wasRunning)) return;
        wasRunning=director.Running;
        float station = wasRunning && director.Player != null ? director.Player.RenderStation(director.Distance) : 0f;
        Frame(station,out var offset,out float pitch,out float fov);
        follow.yawRelativeOffset=offset;follow.yawRelativeRotation=Quaternion.Euler(pitch,0,0);lens.fieldOfView=fov;
    }
}

