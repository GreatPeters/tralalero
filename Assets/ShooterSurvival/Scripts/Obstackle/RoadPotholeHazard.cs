using IndianOceanAssets.ShooterSurvival;
using UnityEngine;

// A road-work sinkhole in one lane. Falling in is death (the existing "fell into a hole" feedback);
// the construction sign and cones ahead make it readable, and the other lanes stay open.
[RequireComponent(typeof(Collider))]
public sealed class RoadPotholeHazard : MonoBehaviour
{
    private bool consumed, highwayRim;
    public const float RimRadius = 1.38f;
    public void UseHighwayRim() => highwayRim = true;
    public static bool InsideRim(Vector3 local)
        => local.x * local.x + local.z * local.z < RimRadius * RimRadius;
    [SerializeField] private bool restrictPlayerToPositiveLocalX;

    public void RestrictPlayerToPositiveLocalX() => restrictPlayerToPositiveLocalX = true;

    public bool TryHitHelper(ExtraHelpBuffScript helper)
        => isActiveAndEnabled && GetComponent<Collider>().enabled && helper != null && helper.SpendContactHealth(helper.currentHealth);
    private void OnTriggerEnter(Collider other)
    {
        var helper=other.GetComponentInParent<ExtraHelpBuffScript>();if(helper!=null){TryHitHelper(helper);return;}
        CheckPlayerCollider(other);
    }

    private void OnTriggerStay(Collider other)
    {
        if ((highwayRim || restrictPlayerToPositiveLocalX) && !consumed) CheckPlayerCollider(other);
    }

    private void CheckPlayerCollider(Collider other)
    {
        if (highwayRim)
        {
            TryHitPlayer(other.GetComponent<PlayerScript>());
            return;
        }
        if (other.GetComponentInParent<ExtraHelpBuffScript>() == null &&
            (!restrictPlayerToPositiveLocalX || other.GetComponentInParent<WeaponScript>() == null))
            TryHitPlayer(other.GetComponentInParent<PlayerScript>());
    }

    public bool TryHitPlayer(PlayerScript player)
    {
        if (!isActiveAndEnabled || !GetComponent<Collider>().enabled || consumed ||
            !TimeManager.isGameRunning || GameSpeed.ModalPaused ||
            player == null || player.IsStationaryCombat || player.currentHealth <= 0f) return false;
        Vector3 footprint = transform.InverseTransformPoint(player.transform.position);
        if (highwayRim && !InsideRim(footprint) || restrictPlayerToPositiveLocalX && footprint.x <= .0001f)
            return false;
        consumed = true;
        player.DieFromHazard(true);
        return true;
    }

    private void OnEnable() => consumed = false;
}
