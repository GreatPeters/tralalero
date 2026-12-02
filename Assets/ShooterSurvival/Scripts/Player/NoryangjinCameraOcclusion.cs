using System.Collections.Generic;
using UnityEngine;

namespace IndianOceanAssets.ShooterSurvival
{
    // Opt-in for the SR18 gameplay camera. Geometry, colliders and shared materials stay intact.
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Camera))]
    public sealed class NoryangjinCameraOcclusion : MonoBehaviour
    {
        [SerializeField] private Transform player;
        [SerializeField] private Transform roadRoot;
        [SerializeField] private Transform[] additionalOccluderGroups = System.Array.Empty<Transform>();
        [SerializeField] private Transform[] clearViewGroups = System.Array.Empty<Transform>();
        [SerializeField] private Transform walkingFloorCollider;
        [SerializeField] private Renderer[] walkingFloorVisuals = System.Array.Empty<Renderer>();
        [SerializeField] private bool inspectCombinedRoads;
        [SerializeField] private bool feedbackTransparency;
        [SerializeField,Range(.05f,.5f)] private float feedbackOpacity=.18f;
        [SerializeField, Min(0f)] private float viewAhead = 18f;
        [SerializeField, Min(0f)] private float clearance = 2f;
        private sealed class OccluderGroup
        {
            public Renderer[] renderers;
            public Transform anchor;
            public Bounds localBounds;
            public bool explicitScenery, fullyHide, affected, roof;
            public Bounds indexedBounds;
            public int queryStamp;
            public Bounds WorldBounds => TransformBounds(anchor.localToWorldMatrix, localBounds);
        }
        private readonly List<OccluderGroup> candidateGroups = new();
        // The Highway Roads hierarchy is authored stationary geometry. Other chapters
        // include moving lifts, shutters and floor owners and retain live bounds.
        const float SectionLength = 32f;
        readonly Dictionary<Vector2Int,List<OccluderGroup>> sections = new();
        readonly List<OccluderGroup> liveGroups = new(), queryGroups = new(), affectedGroups = new();
        readonly List<(Renderer renderer, bool enabled, bool active)> nearbyStates = new();
        readonly List<Matrix4x4> liveMatrices = new();
        readonly List<(Renderer renderer, Bounds bounds)> nearbyMovingParts = new();
        int queryStamp;
        Vector2Int firstSection,lastSection;
        bool supportEnabled;
        bool poseSensitive;
        Bounds reuseVolume;
        bool highwayIndex, poseValid, previousPreferHidden, fadeAnimating;
        Vector3 lastEye,lastPlayer;
        Quaternion lastEyeRotation,lastPlayerRotation;
        Matrix4x4 roadMatrix;
        public int ScannedGroupCount { get; private set; }
        public void IndexHighwayRoads()
        {
            highwayIndex = roadRoot && roadRoot.name == "Roads" && gameObject.scene.name == "HighWay";
            if(highwayIndex)BuildHighwayIndex();
        }
        private readonly Dictionary<Renderer, bool> hidden = new();
        private readonly Dictionary<Renderer, Chapter45SceneryGroup[]> sceneryOwners = new();
        private bool HiddenByFloor(Renderer renderer)
        {
            if (!sceneryOwners.TryGetValue(renderer, out var owners))
                sceneryOwners[renderer] = owners = renderer.GetComponentsInParent<Chapter45SceneryGroup>(true);
            foreach (var owner in owners) if (owner != null && owner.Hidden) return true;
            return false;
        }
        private void RestoreRenderer(Renderer renderer, bool original)
        {
            if (renderer != null) renderer.forceRenderingOff = original || HiddenByFloor(renderer);
        }
        private readonly List<Renderer> restored = new();
        private readonly HashSet<Transform> traversedRoads = new();
        private readonly HashSet<Renderer> floorVisuals = new();
        private readonly Dictionary<Renderer, TemporarySceneryFade> faded = new();
        private NoryangjinRoadHeightFollower heightFollower;
        private readonly HashSet<Chapter45Lift> openDoorOwners = new();
        private static readonly float[] FeedbackLookAhead={0,8,18};
        public int HiddenCount => hidden.Count;
        public int FadedCount => faded.Count;
        public int CandidateGroupCount => candidateGroups.Count;
        public int VisitedGroupCount { get; private set; }
        // Runtime camera owner override; authored transparency settings remain unchanged.
        public bool PreferHiddenOccluders { get; set; }
        public float SceneryOpacity(Renderer renderer) => faded.TryGetValue(renderer,out var fade)?fade.Opacity:1f;

        public void Configure(Transform target, Transform roads)
        {
            highwayIndex=false;
            RestoreAll(); player = target; roadRoot = roads; CacheRenderers();
        }
        public void ConfigureAdditionalOccluders(Transform[] groups)
        {
            RestoreAll(); additionalOccluderGroups = groups ?? System.Array.Empty<Transform>(); CacheRenderers();
        }
        public void ConfigureClearViewOccluders(Transform[] groups,bool combinedRoads)
        {
            RestoreAll();clearViewGroups=groups??System.Array.Empty<Transform>();inspectCombinedRoads=combinedRoads;CacheRenderers();
        }
        public void ConfigureFeedbackTransparency(Transform[] groups)
        {
            feedbackTransparency=true;feedbackOpacity=.25f;ConfigureClearViewOccluders(groups,true);
        }
        public void ConfigureWalkingFloor(Transform support,Renderer[] visuals)
        {
            RestoreAll();walkingFloorCollider=support;walkingFloorVisuals=visuals??System.Array.Empty<Renderer>();
            floorVisuals.Clear();foreach(var renderer in walkingFloorVisuals)if(renderer!=null)floorVisuals.Add(renderer);
        }
        private bool IsWalkingSurface(Renderer renderer)=>traversedRoads.Contains(renderer.transform)||
            walkingFloorCollider!=null&&traversedRoads.Contains(walkingFloorCollider)&&floorVisuals.Contains(renderer);
        private void OnEnable() => CacheRenderers();
        private void OnDisable() => RestoreAll();
        private void OnDestroy() => RestoreAll();
        private void CacheRenderers()
        {
            poseValid=false;
            floorVisuals.Clear();foreach(var renderer in walkingFloorVisuals)if(renderer!=null)floorVisuals.Add(renderer);
            candidateGroups.Clear();sceneryOwners.Clear();var seen = new HashSet<Renderer>();
            foreach(var group in clearViewGroups)
            {
                if(group==null)continue;var renderers=new List<Renderer>();
                foreach(var renderer in group.GetComponentsInChildren<Renderer>(true))if(seen.Add(renderer))renderers.Add(renderer);
                if(renderers.Count>0)AddGroup(group,renderers.ToArray(),true,true);
            }
            if (additionalOccluderGroups != null) foreach (var group in additionalOccluderGroups)
            {
                if (group == null) continue;
                var renderers = new List<Renderer>();
                foreach (var renderer in group.GetComponentsInChildren<Renderer>(true)) if (seen.Add(renderer)) renderers.Add(renderer);
                if (renderers.Count > 0) AddGroup(group,renderers.ToArray(),true,false);
            }
            if (roadRoot != null) foreach (var renderer in roadRoot.GetComponentsInChildren<Renderer>(true))
                if (seen.Add(renderer)) AddGroup(renderer.transform,new[]{renderer},false,false);
            if (highwayIndex && roadRoot) BuildHighwayIndex();
        }
        void BuildHighwayIndex()
        {
            poseValid=false;
            sections.Clear(); liveGroups.Clear(); liveMatrices.Clear(); affectedGroups.Clear();
            firstSection=new Vector2Int(int.MaxValue,int.MaxValue);
            lastSection=new Vector2Int(int.MinValue,int.MinValue);
            roadMatrix=roadRoot.localToWorldMatrix;
            foreach(var group in candidateGroups)
            {
                if(!group.anchor)continue;
                if(group.affected)affectedGroups.Add(group);
                foreach(var r in group.renderers)
                    if(r && !sceneryOwners.ContainsKey(r))
                        sceneryOwners.Add(r,r.GetComponentsInParent<Chapter45SceneryGroup>(true));
                group.indexedBounds=group.WorldBounds;
                var first=Cell(group.indexedBounds.min);
                var last=Cell(group.indexedBounds.max);
                if(group.explicitScenery || (long)(last.x-first.x+1)*(last.y-first.y+1)>256)
                {
                    liveGroups.Add(group); liveMatrices.Add(group.anchor.localToWorldMatrix); continue;
                }
                firstSection=Vector2Int.Min(firstSection,first); lastSection=Vector2Int.Max(lastSection,last);
                for(int x=first.x;x<=last.x;x++)
                for(int z=first.y;z<=last.y;z++)
                {
                    var cell=new Vector2Int(x,z);
                    if(!sections.TryGetValue(cell,out var list)) sections.Add(cell,list=new List<OccluderGroup>());
                    list.Add(group);
                }
            }
        }
        static Vector2Int Cell(Vector3 position) => new(Mathf.FloorToInt(position.x/SectionLength),
            Mathf.FloorToInt(position.z/SectionLength));
        void Include(OccluderGroup group)
        {
            if(group.queryStamp==queryStamp)return;
            group.queryStamp=queryStamp;
            queryGroups.Add(group);
        }
        bool CanReuseHighwayPose(Bounds query)
        {
            if(!poseValid || fadeAnimating || previousPreferHidden!=PreferHiddenOccluders ||
                supportEnabled!=(heightFollower && heightFollower.isActiveAndEnabled))return false;
            bool same=lastEye.Equals(transform.position) && lastPlayer.Equals(player.position) &&
                lastEyeRotation.Equals(transform.rotation) && lastPlayerRotation.Equals(player.rotation);
            // Compare with the last evaluated pose so small movements accumulate.
            // At a potential occlusion edge even a sub-centimetre move gets an exact test.
            if(!same && (poseSensitive || (lastEye-transform.position).sqrMagnitude>.0001f ||
                (lastPlayer-player.position).sqrMagnitude>.0001f || Quaternion.Angle(lastEyeRotation,transform.rotation)>.1f ||
                Quaternion.Angle(lastPlayerRotation,player.rotation)>.1f || !reuseVolume.Contains(query.min) ||
                !reuseVolume.Contains(query.max)))return false;
            for(int i=0;i<liveGroups.Count;i++)
            {
                var anchor=liveGroups[i].anchor;
                if(anchor && !anchor.localToWorldMatrix.Equals(liveMatrices[i])) return false;
            }
            foreach(var state in nearbyStates)
                if(!state.renderer || state.enabled!=state.renderer.enabled ||
                    state.active!=state.renderer.gameObject.activeInHierarchy)return false;
            foreach(var part in nearbyMovingParts)
                if(!part.renderer || !part.bounds.Equals(part.renderer.bounds))return false;
            return true;
        }
        private void AddGroup(Transform anchor,Renderer[] renderers,bool explicitScenery,bool fullyHide)
        {
            var bounds=renderers[0].bounds;
            for(int i=1;i<renderers.Length;i++)bounds.Encapsulate(renderers[i].bounds);
            // Padding conservatively covers moving shutter slats/letters; moving the
            // whole authored group is handled by its current transform matrix.
            bounds.Expand(4f);
            candidateGroups.Add(new OccluderGroup{anchor=anchor,renderers=renderers,
                localBounds=TransformBounds(anchor.worldToLocalMatrix,bounds),
                explicitScenery=explicitScenery,fullyHide=fullyHide,
                // Authored roof-bay groups overlap across most of a portrait view;
                // a lighter veil preserves the roof without washing out the aisle.
                roof=anchor.name=="V2Roof"||anchor.name=="CeilingJointBacking"});
        }
        private static Bounds TransformBounds(Matrix4x4 matrix,Bounds bounds)
        {
            var e=bounds.extents;
            var x=matrix.MultiplyVector(new Vector3(e.x,0,0));
            var y=matrix.MultiplyVector(new Vector3(0,e.y,0));
            var z=matrix.MultiplyVector(new Vector3(0,0,e.z));
            return new Bounds(matrix.MultiplyPoint3x4(bounds.center),2f*new Vector3(
                Mathf.Abs(x.x)+Mathf.Abs(y.x)+Mathf.Abs(z.x),
                Mathf.Abs(x.y)+Mathf.Abs(y.y)+Mathf.Abs(z.y),
                Mathf.Abs(x.z)+Mathf.Abs(y.z)+Mathf.Abs(z.z)));
        }
        private void LateUpdate() { if (Application.isPlaying) RefreshVisibility(); }

        public void RefreshVisibility(float deltaTime = -1f)
        {
            ScannedGroupCount=VisitedGroupCount=0;
            if (player == null || roadRoot == null) { RestoreAll(); return; }
            if(highwayIndex && !roadMatrix.Equals(roadRoot.localToWorldMatrix)) IndexHighwayRoads();
            if(deltaTime<0)deltaTime=Application.isPlaying?Time.deltaTime:.2f;
            Vector3 head = player.position + Vector3.up * 1.4f;
            Vector3 forward = Vector3.ProjectOnPlane(player.forward, Vector3.up).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, forward);
            var query=new Bounds(transform.position,Vector3.zero);
            query.Encapsulate(head-side*2);query.Encapsulate(head+side*2);
            query.Encapsulate(head+forward*Mathf.Max(viewAhead,45)+side*2);
            query.Encapsulate(head+forward*Mathf.Max(viewAhead,45)-side*2);
            query.Expand(2f);VisitedGroupCount=0;
            if(highwayIndex && CanReuseHighwayPose(query))return;
            CacheTraversedRoads(forward);
            var candidates=candidateGroups;
            if(highwayIndex)
            {
                queryStamp++; queryGroups.Clear(); nearbyStates.Clear(); nearbyMovingParts.Clear();
                poseSensitive=false; reuseVolume=query; reuseVolume.Expand(.5f);
                for(int i=0;i<liveGroups.Count;i++)
                {
                    var group=liveGroups[i];
                    if(!group.anchor)continue;
                    liveMatrices[i]=group.anchor.localToWorldMatrix;
                    group.indexedBounds=group.WorldBounds;
                    Include(group);
                }
                var first=Vector2Int.Max(firstSection,Cell(reuseVolume.min));
                var last=Vector2Int.Min(lastSection,Cell(reuseVolume.max));
                for(int x=first.x;x<=last.x;x++)
                for(int z=first.y;z<=last.y;z++)
                    if(sections.TryGetValue(new Vector2Int(x,z),out var list))foreach(var group in list)Include(group);
                foreach(var group in affectedGroups)Include(group);
                affectedGroups.Clear(); candidates=queryGroups;
                lastEye=transform.position; lastPlayer=player.position;
                lastEyeRotation=transform.rotation; lastPlayerRotation=player.rotation;
                previousPreferHidden=PreferHiddenOccluders; poseValid=true;
                supportEnabled=heightFollower && heightFollower.isActiveAndEnabled;
            }
            fadeAnimating=false;
            foreach (var candidate in candidates)
            {
                ScannedGroupCount++;
                if(candidate.anchor==null)continue;
                bool nearby=query.Intersects(highwayIndex?candidate.indexedBounds:candidate.WorldBounds);
                if(highwayIndex && !poseSensitive && reuseVolume.Intersects(candidate.indexedBounds))
                {
                    // Indexed road groups contain exactly one immutable tile. The old
                    // height guard excludes it throughout the allowed 1 cm translation.
                    var tile=candidate.renderers[0];
                    poseSensitive=candidate.explicitScenery || candidate.affected || !tile ||
                        (inspectCombinedRoads?tile.bounds.max.y:tile.bounds.min.y)>player.position.y+clearance-.02f;
                }
                // Previously affected groups still restore after leaving the query.
                if(!nearby&&!candidate.affected)continue;
                VisitedGroupCount++;
                var group=candidate.renderers;
                bool blocks = false;
                if(nearby)foreach (var renderer in group)
                {
                    if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy || IsWalkingSurface(renderer)) continue;
                    Bounds bounds = renderer.bounds;
                    if(candidate.explicitScenery)
                    {
                        // Broad look-ahead belongs to explicitly registered indoor roofs/walls.
                        // Ordinary signs must obstruct the nearby play area before fading.
                        blocks=feedbackTransparency&&candidate.fullyHide?FeedbackBlocksView(bounds,head,forward,side):SeverelyBlocks(bounds,transform.position,head,forward,side);
                        if(blocks)break;
                        continue;
                    }
                    // A ramp ahead is ground we are about to walk on, even when its
                    // upper tiles are above the player's current floor-height guard.
                    if (!candidate.explicitScenery && traversedRoads.Contains(renderer.transform)) continue;
                    // Explicit props may combine ground-level posts and overhead
                    // beams in one mesh. The floor-height guard is for roads only.
                    if (candidate.explicitScenery || bounds.min.y > player.position.y + clearance)
                    {
                        bounds.Expand(1f);
                        for (int i = 0; i < 3 && !blocks; i++)
                        {
                            Vector3 target = head + forward * (i == 0 ? 0 : viewAhead) + side * (i == 1 ? -2f : i == 2 ? 2f : 0);
                            blocks = IntersectsView(bounds, transform.position, target);
                        }
                    }
                    else if(inspectCombinedRoads&&bounds.max.y>player.position.y+clearance&&renderer.TryGetComponent<Collider>(out var collider))
                    {
                        for(int i=0;i<3&&!blocks;i++)
                        {
                            var target=head+forward*(i==0?0:viewAhead)+side*(i==1?-2:i==2?2:0);
                            var delta=target-transform.position;
                            blocks=delta.sqrMagnitude>.001f&&IntersectsView(bounds,transform.position,target)&&collider.Raycast(new Ray(transform.position,delta.normalized),out _,delta.magnitude);
                        }
                    }
                    if (blocks) break;
                }
                if(nearby&&candidate.fullyHide)
                {
                    bool any=false;var combined=new Bounds();
                    foreach(var renderer in group)
                    {
                        if(renderer==null||!renderer.enabled||!renderer.gameObject.activeInHierarchy||IsWalkingSurface(renderer))continue;
                        if(!any){combined=renderer.bounds;any=true;}else combined.Encapsulate(renderer.bounds);
                    }
                    blocks=any&&(feedbackTransparency?FeedbackBlocksView(combined,head,forward,side):SeverelyBlocks(combined,transform.position,head,forward,side));
                    // A portal is hollow. Its collision mesh, unlike its AABB, preserves the opening.
                    bool hasMesh=false,meshBlocks=false;
                    if(feedbackTransparency&&blocks)foreach(var renderer in group)
                    {
                        if(renderer==null||!renderer.enabled||!renderer.gameObject.activeInHierarchy||!TryGetOcclusionGeometry(renderer,out var geometry))continue;
                        hasMesh=true;
                        for(int i=0;i<3&&!meshBlocks;i++)
                        {
                            var target=head+forward*(i==0?0:viewAhead)+side*(i==1?-1.5f:i==2?1.5f:0);
                            var delta=target-transform.position;
                            meshBlocks=geometry.Raycast(new Ray(transform.position,delta.normalized),out _,delta.magnitude);
                        }
                    }
                    if(hasMesh)blocks=meshBlocks;
                    // A registered world label very close to the camera can cover upcoming
                    // enemies without intersecting the torso/road rays used for solid scenery.
                    if(any && candidate.anchor.TryGetComponent<TMPro.TextMeshPro>(out _)
                        && NearCameraTextObscuresPlayArea(combined, GetComponent<Camera>())) blocks = true;
                }
                // Treat an authored sign/arch as one visual: its lettering and beam
                // must not remain floating when a panel hides.
                candidate.affected=false;
                foreach (var renderer in group)
                {
                    if(highwayIndex && nearby && renderer)
                    {
                        nearbyStates.Add((renderer,renderer.enabled,renderer.gameObject.activeInHierarchy));
                        if(candidate.explicitScenery)nearbyMovingParts.Add((renderer,renderer.bounds));
                    }
                    if (renderer == null || !renderer.enabled || !renderer.gameObject.activeInHierarchy) continue;
                    // A camera release cannot reveal geometry that another floor still owns as hidden.
                    if (HiddenByFloor(renderer))
                    {
                        if (hidden.TryGetValue(renderer, out bool beforeFloorHide)) { RestoreRenderer(renderer, beforeFloorHide); hidden.Remove(renderer); }
                        if (faded.TryGetValue(renderer, out var floorFade)) { floorFade.Restore(); faded.Remove(renderer); }
                        continue;
                    }
                    bool rendererBlocks=blocks&&!IsWalkingSurface(renderer);
                    if(!PreferHiddenOccluders&&(feedbackTransparency||candidate.explicitScenery&&!candidate.fullyHide))
                    {
                        if(hidden.TryGetValue(renderer,out bool beforeCutaway))
                        { RestoreRenderer(renderer,beforeCutaway);hidden.Remove(renderer); }
                        // Elevated road decks can cross above the current aisle. Their stacked
                        // timber faces need the same light veil as roofs, while the walked floor stays solid.
                        bool overheadRoad = !candidate.explicitScenery && renderer.bounds.min.y > player.position.y + clearance;
                        if(rendererBlocks&&!renderer.forceRenderingOff&&!faded.ContainsKey(renderer))faded.Add(renderer,new TemporarySceneryFade(renderer,feedbackTransparency?(candidate.roof||overheadRoad?.10f:feedbackOpacity):.4f));
                        if(faded.TryGetValue(renderer,out var fade))
                        {
                            fade.Advance(rendererBlocks,deltaTime);
                            fadeAnimating |= !fade.Settled(rendererBlocks);
                            if(fade.Opacity>=1){fade.Restore();faded.Remove(renderer);}
                            else candidate.affected=true;
                        }
                        continue;
                    }
                    if(faded.TryGetValue(renderer,out var previousFade))
                    { previousFade.Restore();faded.Remove(renderer); }
                    if (rendererBlocks && !hidden.ContainsKey(renderer))
                    {
                        hidden.Add(renderer, renderer.forceRenderingOff);
                        renderer.forceRenderingOff = true;
                        candidate.affected=true;
                    }
                    else if (!rendererBlocks && hidden.TryGetValue(renderer, out bool original))
                    {
                        RestoreRenderer(renderer, original);
                        hidden.Remove(renderer);
                    }
                    else if(rendererBlocks&&hidden.ContainsKey(renderer))candidate.affected=true;
                }
                if(highwayIndex && candidate.affected)affectedGroups.Add(candidate);
            }
            restored.Clear();
            foreach (var pair in hidden)
                if (pair.Key == null || !pair.Key.enabled || !pair.Key.gameObject.activeInHierarchy) restored.Add(pair.Key);
            foreach (var renderer in restored)
            {
                if (renderer != null) RestoreRenderer(renderer, hidden[renderer]);
                hidden.Remove(renderer);
            }
            restored.Clear();foreach(var pair in faded)if(pair.Key==null||!pair.Key.enabled||!pair.Key.gameObject.activeInHierarchy)restored.Add(pair.Key);
            foreach(var renderer in restored){faded[renderer].Restore();faded.Remove(renderer);}
            var director = Chapter45Director.Active;
            bool current = director != null && director.Player != null && director.Player.transform == player && director.Running;
            if (current) foreach (var lift in director.lifts)
            {
                if (lift == null || lift.escalator || lift.choiceIndex < 0) continue;
                openDoorOwners.Add(lift);
                bool sameFloor = lift.IsOnCameraFloor(director.route, director.CurrentFloor);
                lift.RefreshOpenDoorVisibility(transform.position, player, sameFloor && !director.IsTransferring);
            }
            else { foreach (var lift in openDoorOwners) if (lift != null) lift.RestoreOpenDoorVisibility(); openDoorOwners.Clear(); }
        }
        public static bool NearCameraTextObscuresPlayArea(Bounds bounds, Camera camera)
        {
            if(camera == null) return false;
            float depth = camera.WorldToViewportPoint(bounds.center).z;
            if(depth <= camera.nearClipPlane || depth > 4f) return false;
            float minX = float.PositiveInfinity, minY = float.PositiveInfinity;
            float maxX = float.NegativeInfinity, maxY = float.NegativeInfinity;
            for(int x=-1;x<=1;x+=2) for(int y=-1;y<=1;y+=2) for(int z=-1;z<=1;z+=2)
            {
                var point = camera.WorldToViewportPoint(bounds.center + Vector3.Scale(bounds.extents, new Vector3(x,y,z)));
                if(point.z <= 0) continue;
                minX=Mathf.Min(minX,point.x);maxX=Mathf.Max(maxX,point.x);
                minY=Mathf.Min(minY,point.y);maxY=Mathf.Max(maxY,point.y);
            }
            return maxX > .1f && minX < .9f && maxY > .2f && minY < .85f
                && (maxX-minX > 1f || maxY-minY > .5f);
        }
        private static bool TryGetOcclusionGeometry(Renderer renderer,out MeshCollider geometry)
        {
            if(renderer.TryGetComponent(out geometry))return true;
            // Split pier visuals keep their original collision mesh on the parent.
            // Their combined AABB spans the empty aisle between the two side posts.
            var parent=renderer.transform.parent;
            if(parent!=null&&parent.TryGetComponent<NoryangjinRoadScenerySplit>(out var split)&&split.overhead==renderer
                &&parent.TryGetComponent(out geometry)&&geometry.sharedMesh==split.source)return true;
            geometry=null;return false;
        }
        public static bool SeverelyBlocks(Bounds bounds,Vector3 camera,Vector3 torso,Vector3 forward,Vector3 side)
        {
            int body=0,road=0,ahead=0;
            for(int i=-1;i<=1;i++)
            {
                if(IntersectsView(bounds,camera,torso+side*(i*.65f)))body++;
                if(IntersectsView(bounds,camera,torso+forward*6+side*(i*1.2f)))road++;
                if(IntersectsView(bounds,camera,torso+forward*12+side*(i*1.2f)))ahead++;
            }
            // Covering the shark, or hanging across the lanes just ahead where enemies and bonuses are read.
            return body>=2&&road>=2||road>=2&&ahead>=2;
        }
        private bool FeedbackBlocksView(Bounds bounds,Vector3 head,Vector3 forward,Vector3 side)
        {
            if(bounds.SqrDistance(transform.position)>70*70)return false;
            // A small roof tile can cover the shark without also covering the road six metres ahead.
            // Sample the body and upcoming aisle separately; side walls parallel to travel stay solid.
            foreach(float ahead in FeedbackLookAhead)
                for(int lateral=-1;lateral<=1;lateral++)
                    if(IntersectsView(bounds,transform.position,head+forward*ahead+side*lateral*.8f))return true;
            return false;
        }
        private void CacheTraversedRoads(Vector3 forward)
        {
            traversedRoads.Clear();
            if (heightFollower == null || heightFollower.transform != player)
                heightFollower = player.GetComponent<NoryangjinRoadHeightFollower>();
            if (heightFollower == null) return;
            for (int direction=0;direction<2;direction++)
            {
                float sign=direction==0?-1f:1f;
                Vector3 sample = player.position;
                float reach = sign < 0f ? 4f : viewAhead + 3f;
                for (float distance = 0f; distance <= reach; distance += .5f)
                {
                    if (!heightFollower.TryProjectPosition(sample, forward, out var supported, out var collider)) break;
                    if (collider != null) traversedRoads.Add(collider.transform);
                    sample = supported + forward * (sign * .5f);
                }
            }
        }
        private static bool IntersectsView(Bounds bounds, Vector3 from, Vector3 to)
        {
            Vector3 delta = to - from;
            return delta.sqrMagnitude > .0001f && bounds.IntersectRay(new Ray(from, delta.normalized), out float distance) && distance <= delta.magnitude;
        }
        private void RestoreAll()
        {
            poseValid=false;
            foreach (var lift in openDoorOwners) if (lift != null) lift.RestoreOpenDoorVisibility();
            openDoorOwners.Clear();
            foreach (var pair in hidden) RestoreRenderer(pair.Key, pair.Value);
            hidden.Clear();
            foreach(var fade in faded.Values)fade.Restore();faded.Clear();
        }
    }
}
