using System.Linq;
using UnityEngine;

public sealed partial class HighwayChapter2Revision
{
    Transform BuildBalconyFacade(Transform facade,GameObject prefab,Material atlasFinish,Material ivory,Material stone,Material pane)
    {
        var size=new Vector3(7.8f,10.5f,3.6f);
        var center=new Vector3(0,4.1f,-3.05f);
        var slot=new GameObject("Road-facing balcony mount").transform;
        slot.SetParent(facade,false);
        // The road is elevated here. Continue the foundation from the shell down to the meadow.
        var ground=owner.transform.Find("HighwayChapter2_20260927/Korean city scenery/Landscape base");
        float baseY=ground && ground.TryGetComponent<Renderer>(out var r) ? r.bounds.max.y-facade.position.y : -5.1f;
        float sill=center.y-size.y*.5f;
        void Foundation(float top)
        {
            if(baseY<top)
                Surface(facade,"Concrete foundation",new Vector3(0,(baseY+top)*.5f,center.z),new Vector3(7.75f,top-baseY,3.55f),stone);
        }
        if(prefab)
        {
            var model=Visual(prefab,facade,"Meshy balcony facade",size);
            var bounds=LocalVisualBounds(model,model);
            if(bounds.size.x>.01f && bounds.size.y>.01f && bounds.size.z>.01f)
            {
                model.localScale=new Vector3(size.x/bounds.size.x,size.y/bounds.size.y,size.z/bounds.size.z);
                model.localPosition=center-Vector3.Scale(bounds.center,model.localScale);
                var socket=model.GetComponentsInChildren<Transform>(true).FirstOrDefault(t=>t.name=="BalconyMount");
                // Measured floor of the socketless Meshy FBX, in fitted facade metres.
                var deck=socket ? facade.InverseTransformPoint(socket.position) : new Vector3(-1.70f,2.25f,-1.79f);
                float lift=4.8f-deck.y;
                model.localPosition+=Vector3.up*lift;
                slot.localPosition=deck+Vector3.up*lift;
                Foundation(sill+lift);
                // Keep the facade's reflection keywords on the runtime finish to avoid extra Android shader variants.
                if(atlasFinish)foreach(var renderer in model.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var slots=renderer.sharedMaterials;
                    for(int i=0;i<slots.Length;i++)
                        if(!slots[i] || !slots[i].mainTexture || slots[i].mainTexture==atlasFinish.mainTexture)
                            slots[i]=atlasFinish;
                    renderer.sharedMaterials=slots;
                }
                return slot;
            }
            model.gameObject.SetActive(false);Destroy(model.gameObject);
        }

        Foundation(sill);
        slot.localPosition=new Vector3(0,4.8f,-.52f);
        // A set-back backing wall and continuous masonry piers give the windows real reveals.
        Surface(facade,"Ivory backing wall",center-Vector3.forward*.19f,new Vector3(size.x,size.y,3.22f),ivory);
        const float front=-1.44f;
        for(int i=0;i<4;i++)
            Surface(facade,"Vertical masonry pier",new Vector3(-3.60f+i*2.40f,center.y,front),
                new Vector3(i==0||i==3?.60f:.42f,size.y,.38f),ivory);
        float[] floorTops={1.05f,4.8f,7.65f,9.35f};
        float bottom=sill;
        for(int row=0;row<floorTops.Length;row++)
        {
            float top=floorTops[row];
            float band=row==0?top-bottom:Mathf.Max(.18f,top-bottom-1.52f);
            Surface(facade,"Warm concrete spandrel",new Vector3(0,top-band*.5f,front),new Vector3(size.x,band,.38f),row%2==0?stone:ivory);
            if(row<3)for(int col=-1;col<=1;col++)
            {
                float x=col*2.4f;
                Surface(facade,"Recessed sliding glass",new Vector3(x,top+.79f,-1.615f),new Vector3(1.99f,1.51f,.045f),pane);
                Surface(facade,"Window meeting rail",new Vector3(x+.15f,top+.79f,-1.57f),new Vector3(.060f,1.51f,.05f),ivory);
            }
            bottom=top;
        }
        Surface(slot,"Balcony slab",new Vector3(0,-.12f,-.04f),new Vector3(3.25f,.24f,2.18f),stone);
        Surface(slot,"Roadside handrail",new Vector3(0,.84f,.88f),new Vector3(3.16f,.09f,.09f),dark);
        for(int i=0;i<5;i++)
            Surface(slot,"Balcony rail post",new Vector3(-1.53f+i*.765f,.42f,.88f),new Vector3(.065f,.84f,.065f),dark);
        return slot;
    }

    bool BindResident(GameObject prefab)
    {
        if(!prefab)return false;
        var actor=Instantiate(prefab,balcony).transform;
        actor.name="Balcony resident";
        foreach(var animator in actor.GetComponentsInChildren<Animator>(true))animator.enabled=false;
        foreach(var collider in actor.GetComponentsInChildren<Collider>(true))collider.enabled=false;
        var bones=actor.GetComponentsInChildren<Transform>(true);
        Transform Bone(string name)=>System.Array.Find(bones,t=>t.name==name);
        residentArm=Bone("RightArm");residentElbow=Bone("RightForeArm");residentHand=Bone("RightHand");
        var left=Bone("LeftArm");var leftElbow=Bone("LeftForeArm");var leftHand=Bone("LeftHand");
        var skin=actor.GetComponentInChildren<SkinnedMeshRenderer>(true);
        if(!residentArm || !residentElbow || !residentHand || !left || !skin || !skin.sharedMesh)
        {
            actor.gameObject.SetActive(false);Destroy(actor.gameObject);return false;
        }
        // Orient the actual skeleton and measure the skinned body (the prefab has no static body mesh).
        var across=Vector3.ProjectOnPlane(residentArm.position-left.position,Vector3.up);
        actor.Rotate(Vector3.up,Vector3.SignedAngle(across,balcony.right,Vector3.up),Space.World);
        var baked=new Mesh();
        skin.BakeMesh(baked);
        Bounds fit=default;
        var vertices=baked.vertices;
        for(int i=0;i<vertices.Length;i++)
        {
            var point=balcony.InverseTransformPoint(skin.transform.TransformPoint(vertices[i]));
            if(i==0)fit=new Bounds(point,Vector3.zero);else fit.Encapsulate(point);
        }
        Destroy(baked);
        if(fit.size.y<.01f){actor.gameObject.SetActive(false);Destroy(actor.gameObject);return false;}
        float scale=1.9f/fit.size.y;
        actor.localScale*=scale;
        actor.localPosition-=new Vector3(fit.center.x,fit.min.y,fit.center.z)*scale;
        if(leftElbow && leftHand)
        {
            AimResidentBone(left,leftElbow,new Vector3(-.32f,-.92f,.18f));
            AimResidentBone(leftElbow,leftHand,new Vector3(-.19f,-.65f,.73f));
        }
        return true;
    }

    void BuildFallbackResident()
    {
        var coat=Look5Lit(null,new Color(.77f,.40f,.20f));
        var skin=Look5Lit(null,new Color(.82f,.60f,.44f));
        void Oval(Transform parent,string name,Vector3 at,Vector3 size,Material mat)
        {
            var piece=GameObject.CreatePrimitive(PrimitiveType.Sphere);
            piece.name=name;piece.transform.SetParent(parent,false);
            piece.transform.localPosition=at;piece.transform.localScale=size;
            piece.GetComponent<Collider>().enabled=false;piece.GetComponent<Renderer>().sharedMaterial=mat;
        }
        Oval(balcony,"Jacket",new Vector3(0,1.11f,0),new Vector3(.62f,.72f,.40f),coat);
        for(int side=-1;side<=1;side+=2)
        {
            Oval(balcony,"Trouser leg",new Vector3(side*.14f,.52f,0),new Vector3(.25f,.88f,.29f),dark);
            Oval(balcony,"Shoe",new Vector3(side*.14f,.10f,.07f),new Vector3(.23f,.19f,.39f),dark);
        }
        Oval(balcony,"Face",new Vector3(0,1.63f,0),new Vector3(.34f,.44f,.33f),skin);
        Oval(balcony,"Hair",new Vector3(0,1.78f,-.04f),new Vector3(.36f,.19f,.32f),dark);
        Oval(balcony,"Relaxed sleeve",new Vector3(-.32f,1.11f,.02f),new Vector3(.21f,.49f,.23f),coat);
        Oval(balcony,"Free hand",new Vector3(-.33f,.85f,.08f),new Vector3(.16f,.23f,.15f),skin);
        Transform Joint(Transform parent,string name,Vector3 position)
        {
            var joint=new GameObject(name).transform;joint.SetParent(parent,false);joint.localPosition=position;return joint;
        }
        residentArm=Joint(balcony,"RightArm",new Vector3(.27f,1.33f,0));
        residentElbow=Joint(residentArm,"RightForeArm",Vector3.forward*.32f);
        residentHand=Joint(residentElbow,"RightHand",Vector3.forward*.30f);
        Oval(residentArm,"Rolled sleeve",Vector3.forward*.14f,new Vector3(.22f,.22f,.40f),coat);
        Oval(residentElbow,"Forearm",Vector3.forward*.14f,new Vector3(.15f,.15f,.32f),skin);
        Oval(residentHand,"Throw hand",Vector3.zero,new Vector3(.16f,.15f,.18f),skin);
    }

    void AimResidentBone(Transform joint,Transform tip,Vector3 direction)
    {
        joint.rotation=Quaternion.FromToRotation(tip.position-joint.position,balcony.TransformDirection(direction))*joint.rotation;
    }

    void HideBalcony()
    {
        if(balcony)balcony.gameObject.SetActive(false);
        if(firstBalconyLight)firstBalconyLight.gameObject.SetActive(false);
    }

    void PoseResidentThrow(float age)
    {
        float wind=Mathf.SmoothStep(0,1,age/(BottleThrowLead*.55f));
        float release=Mathf.SmoothStep(0,1,Mathf.InverseLerp(BottleThrowLead*.55f,BottleThrowLead,age));
        float rest=Mathf.SmoothStep(0,1,(age-BottleThrowLead)/.42f);
        var upper=Vector3.Lerp(new Vector3(.62f,.18f,.32f),new Vector3(.44f,.85f,-.28f),wind);
        var lower=Vector3.Lerp(new Vector3(.05f,.88f,.32f),new Vector3(-.16f,.91f,-.46f),wind);
        upper=Vector3.Lerp(Vector3.Lerp(upper,new Vector3(.22f,.76f,.65f),release),new Vector3(.38f,-.72f,.48f),rest);
        lower=Vector3.Lerp(Vector3.Lerp(lower,new Vector3(-.12f,.57f,.81f),release),new Vector3(.1f,-.45f,.8f),rest);
        residentArm.localRotation=residentArmBind;residentElbow.localRotation=residentElbowBind;
        AimResidentBone(residentArm,residentElbow,upper);
        AimResidentBone(residentElbow,residentHand,lower);
    }
}
