using UnityEngine;

// Construct a damaged compact sedan with actual open apertures; the doors are not overlays
// over a closed vehicle mesh. The hand-painted, opaque VFX use shared unlit materials and no lights.
public sealed class HighwayFireCarVisual
{
    readonly Transform car;
    readonly Transform[] doors=new Transform[2], smoke=new Transform[15], ember=new Transform[6];
    readonly Transform[,] flames=new Transform[2,10];
    readonly Material[] owned=new Material[12];
    const int Shell=0, Shade=1, Trim=2, Glass=3, Lamp=4, Red=5, Smoke0=6, Smoke1=7, Smoke2=8, Fire=9, Orange=10, Core=11;
    readonly Mesh bevel, flameShape, effectOrb;
    readonly bool mobile=Application.platform==RuntimePlatform.Android;
    float burstAt=-1f, nextVfxFrame;
    bool wasVisible, previouslyJets;
    public const int AndroidSmokeCount=8, AndroidEmberCount=3;
    public const float AndroidVfxInterval=1f/30f;
    public HighwayFireCarVisual(Transform parent)
    {
        car=new GameObject("Fire car sedan").transform;car.SetParent(parent,false);
        Color[] palette={new(.72f,.78f,.78f),new(.38f,.45f,.46f),new(.08f,.1f,.11f),new(.12f,.27f,.31f),new(1f,.90f,.56f),new(.74f,.08f,.035f),
            new(.13f,.15f,.16f),new(.24f,.25f,.25f),new(.37f,.39f,.38f),new(.97f,.23f,.025f),new(1f,.54f,.035f),new(1f,.88f,.26f)};
        var shader=Shader.Find("Universal Render Pipeline/Unlit");
        for(int i=0;i<owned.Length;i++){owned[i]=new Material(shader);owned[i].color=palette[i];}
        bevel=MakeBevel();flameShape=MakeFlame();effectOrb=MakeEffectOrb();
        var compact = Resources.Load<GameObject>("Highway/FireCar/DamagedCompact");
        MeshFilter shellFilter=null;
        Mesh[] panels={Resources.Load<Mesh>("Highway/FireCar/DamagedCompact_LeftDoor"),
            Resources.Load<Mesh>("Highway/FireCar/DamagedCompact_RightDoor")};
        var cutShell=Resources.Load<Mesh>("Highway/FireCar/DamagedCompact_Shell");
        if (compact)
        {
            var shell = HighwayChapter2Revision.Visual(compact, car, "Damaged compact shell",
                new Vector3(2.66f, 1.80f, 4.47f), -90f);
            var bounds = HighwayChapter2Revision.LocalVisualBounds(shell, car);
            shell.localScale = new Vector3(2.66f / bounds.size.x, 1.80f / bounds.size.y, 4.47f / bounds.size.z);
            bounds = HighwayChapter2Revision.LocalVisualBounds(shell, car);
            shell.localPosition -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            HighwayChapter2Revision.BindAlbedo(shell, "Highway/FireCar/DamagedCompact");
            if(cutShell && panels[0] && panels[1])
            {
                shellFilter=shell.GetComponentInChildren<MeshFilter>();
                shellFilter.sharedMesh=cutShell;
                Part("Cabin floor",car,new(0,.48f,-.19f),new(2.06f,.10f,2.08f),Trim);
                for(int side=-1;side<=1;side+=2)
                {
                    Part("Seat cushion",car,new(side*.49f,.63f,.16f),new(.65f,.22f,.74f),Trim);
                    Part("Seat back",car,new(side*.49f,.93f,-.17f),new(.63f,.65f,.16f),Shade).localRotation=Quaternion.Euler(-9,0,0);
                }
            }
        }
        for(int i=0;i<2;i++)
        {
            int side=i==0?-1:1;
            var pin=new GameObject(i==0?"Left front door hinge":"Right front door hinge").transform;
            pin.SetParent(car,false);pin.localPosition=new Vector3(side*.99f,.85f,.68f);doors[i]=pin;
            if(shellFilter)
            {
                var door=new GameObject("Textured front door",typeof(MeshFilter),typeof(MeshRenderer));
                // Copy the FBX rest transform, then change pivot with its world pose preserved.
                door.transform.SetParent(shellFilter.transform,false);
                door.transform.SetParent(pin,true);
                door.GetComponent<MeshFilter>().sharedMesh=panels[i];
                door.GetComponent<MeshRenderer>().sharedMaterials=new[]{shellFilter.GetComponent<MeshRenderer>().sharedMaterial,owned[Trim]};
            }
            for(int j=0;j<10;j++)flames[i,j]=Part("Side flame tongue",car,Vector3.zero,Vector3.one,j<5?Fire:j<8?Orange:Core,flameShape);
        }
        for(int i=0;i<(mobile?AndroidSmokeCount:smoke.Length);i++)
            smoke[i]=EffectPuff("Rising smoke puff",Smoke0+i%3);
        for(int i=0;i<(mobile?AndroidEmberCount:ember.Length);i++)
            ember[i]=EffectPuff("Engine ember",i%2==0?Core:Orange);
        car.gameObject.SetActive(false);
    }
    public void Pose(Vector3 position,Quaternion rotation)=>car.SetPositionAndRotation(position,rotation);
    public void Show(bool visible,float clock,float angle01,bool jets)
    {
        if(car.gameObject.activeSelf!=visible)car.gameObject.SetActive(visible);
        if(!visible){wasVisible=false;return;}
        bool stateChanged=!wasVisible||jets!=previouslyJets;
        wasVisible=true;previouslyJets=jets;
        if(jets&&burstAt<0)burstAt=clock;
        for(int i=0;i<2;i++)
            doors[i].localRotation=Quaternion.Euler(0,-(i==0?-1:1)*65f*angle01,0);
        if(mobile && !stateChanged && Time.unscaledTime<nextVfxFrame)return;
        nextVfxFrame=Time.unscaledTime+AndroidVfxInterval;
        for(int i=0;i<2;i++)
        {
            int sign=i==0?-1:1;
            for(int j=0;j<10;j++)
            {
                var lobe=flames[i,j];if(lobe.gameObject.activeSelf!=jets)lobe.gameObject.SetActive(jets);if(!jets)continue;
                float u=j<5?.16f*(j+1):j<8?.19f+.214f*(j-5):.24f+.32f*(j-8);
                float t=clock*16.5f+j*1.57f+i*2.1f;
                float burst=Mathf.Lerp(1.24f,1f,Mathf.Clamp01((clock-burstAt)*3f));
                float flutter=1f+.16f*Mathf.Sin(t);
                float lane = i==0 ? HighwayChapter2Revision.FireInnerLane : HighwayChapter2Revision.FireOuterLane;
                float center = lane - HighwayChapter2Revision.FireBodyLane;
                float half = HighwayChapter2Revision.FireFlameHalfWidth;
                float band = j<5 ? 1f : j<8 ? .75f : .50f;
                float width = Mathf.Min(half*.94f, band*.68f*flutter*burst);
                // The normalized tongue spans exactly [-.5,.5] in X and begins at Y=0.
                // Animate in this lane-aligned frame so burst and flutter cannot cross the strip.
                lobe.localRotation = sign<0 ? Quaternion.Euler(0,180,0) : Quaternion.identity;
                lobe.localScale = new Vector3(2f*width, (.85f+.42f*u)*flutter*band, .70f*band);
                lobe.localPosition = new Vector3(center+sign*(2f*u-1f)*(half-width),
                    .06f+.28f*Mathf.Sin(u*Mathf.PI), -.12f+(j%3-1)*.42f);
            }
        }
        int smokeCount=mobile?AndroidSmokeCount:smoke.Length;
        for(int i=0;i<smokeCount;i++)
        {
            float a=Mathf.Repeat(clock*.51f+i/(float)smokeCount,1f);
            float width=(.48f+a*1.52f)*(mobile?1.08f:1f);
            var puff=smoke[i];
            puff.localPosition=new Vector3(Mathf.Sin(i*2.37f+clock*1.7f)*width*.37f+a*.46f,1.05f+a*5.15f,1.25f-a*2.43f+.27f*Mathf.Cos(i*1.98f));
            float fade=Mathf.Lerp(1f,.48f,Mathf.InverseLerp(.82f,1f,a));
            puff.localScale=width*fade*new Vector3(1.03f,.84f,1.0f);
        }
        for(int i=0;i<(mobile?AndroidEmberCount:ember.Length);i++)
        {
            float a=Mathf.Repeat(clock*(i<3?1.4f:1.05f)+i*.17f,1f);
            ember[i].localPosition=new Vector3((i%3-1)*.33f,1.04f+a*(i<3?.73f:.43f),1.34f-(i%2)*.43f);
            ember[i].localScale=new Vector3(.32f,.68f,.40f)*Mathf.Lerp(1,.32f,a);
        }
    }
    Transform Part(string name,Transform parent,Vector3 pos,Vector3 size,int mat,Mesh overrideMesh=null)
    {
        var go=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
        go.GetComponent<MeshFilter>().sharedMesh=overrideMesh?overrideMesh:bevel;
        var r=go.GetComponent<MeshRenderer>();r.sharedMaterial=owned[mat];
        if(overrideMesh)r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        return Put(go.transform,parent,pos,size);
    }
    Transform EffectPuff(string name,int mat)
    {
        if(!mobile)return Orb(name,car,Vector3.zero,Vector3.one,mat);
        var t=Part(name,car,Vector3.zero,Vector3.one,mat,effectOrb);
        t.GetComponent<Renderer>().receiveShadows=false;
        return t;
    }
    static Mesh MakeEffectOrb()
    {
        // 120 triangles, shared by every mobile puff/ember rather than Unity's dense sphere.
        const int stacks=6, sides=12;
        var verts=new System.Collections.Generic.List<Vector3>{Vector3.up*.5f};
        for(int i=1;i<stacks;i++)
        {
            float a=i*Mathf.PI/stacks;
            for(int j=0;j<sides;j++)
            {
                float b=j*2*Mathf.PI/sides;
                verts.Add(new Vector3(Mathf.Sin(a)*Mathf.Cos(b),Mathf.Cos(a),Mathf.Sin(a)*Mathf.Sin(b))*.5f);
            }
        }
        int end=verts.Count;verts.Add(Vector3.down*.5f);
        var faces=new System.Collections.Generic.List<int>();
        void Face(int i,int j,int k)
        {
            if(Vector3.Dot(Vector3.Cross(verts[j]-verts[i],verts[k]-verts[i]),verts[i]+verts[j]+verts[k])<0)
            {int swap=j;j=k;k=swap;}
            faces.Add(i);faces.Add(j);faces.Add(k);
        }
        for(int j=0;j<sides;j++)
        {
            int n=(j+1)%sides;Face(0,1+j,1+n);
            for(int i=0;i<stacks-2;i++)
            {
                int a=1+i*sides+j,b=1+i*sides+n,c=a+sides,d=b+sides;
                Face(a,c,b);Face(b,c,d);
            }
            Face(end,end-sides+n,end-sides+j);
        }
        var mesh=new Mesh{name="Mobile fire smoke orb"};mesh.SetVertices(verts);mesh.SetTriangles(faces,0);mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
    }
    Transform Orb(string name,Transform parent,Vector3 pos,Vector3 size,int mat)
    {
        var go=GameObject.CreatePrimitive(PrimitiveType.Sphere);go.name=name;
        var c=go.GetComponent<Collider>();c.enabled=false;Object.Destroy(c);
        var r=go.GetComponent<Renderer>();r.sharedMaterial=owned[mat];r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.receiveShadows=false;
        return Put(go.transform,parent,pos,size);
    }
    static Transform Put(Transform t,Transform p,Vector3 pos,Vector3 size)
    {t.SetParent(p,false);t.localPosition=pos;t.localScale=size;return t;}
    static Mesh MakeBevel()
    {
        var v=new Vector3[16];var tris=new System.Collections.Generic.List<int>(84);
        var xz=new Vector2[]{new(-.40f,-.50f),new(-.5f,-.39f),new(-.5f,.39f),new(-.40f,.5f),new(.40f,.5f),new(.5f,.39f),new(.5f,-.39f),new(.40f,-.5f)};
        for(int i=0;i<8;i++){v[i]=new Vector3(xz[i].x,-.5f,xz[i].y);v[i+8]=new Vector3(xz[i].x*.92f,.5f,xz[i].y*.94f);}
        for(int i=0;i<8;i++){int n=(i+1)%8;tris.AddRange(new[]{i,n,n+8,i,n+8,i+8});}
        for(int i=1;i<7;i++){tris.AddRange(new[]{0,i+1,i,8,i+8,i+9});}
        var mesh=new Mesh{name="Bevel body panel"};mesh.vertices=v;mesh.SetTriangles(tris,0);mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
    }
    static Mesh MakeFlame()
    {
        // Low-poly teardrop with two swept tips; two faces fold over the middle ridge.
        var flat=new Vector2[]{new(-.52f,-.29f),new(-.45f,.22f),new(-.09f,.43f),new(.35f,.68f),
            new(.26f,.35f),new(.65f,.47f),new(.45f,.06f),new(.52f,-.13f),new(.18f,-.35f)};
        int n=flat.Length;var v=new Vector3[n+2];var tris=new System.Collections.Generic.List<int>(n*6);
        for(int i=0;i<n;i++)v[i]=new Vector3(flat[i].x,flat[i].y,0);
        v[n]=new Vector3(0,-.03f,.43f);v[n+1]=new Vector3(0,-.03f,-.43f);
        for(int i=0;i<n;i++){int j=(i+1)%n;tris.AddRange(new[]{n,j,i,n+1,i,j});}
        for(int i=0;i<v.Length;i++)
            v[i]=new Vector3((v[i].x+.52f)/1.17f-.5f,(v[i].y+.35f)/1.03f,v[i].z);
        var mesh=new Mesh{name="Swept flame tongue"};mesh.vertices=v;mesh.SetTriangles(tris,0);mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
    }
    public void Dispose(){foreach(var m in owned)Object.Destroy(m);Object.Destroy(bevel);Object.Destroy(flameShape);Object.Destroy(effectOrb);}
}
