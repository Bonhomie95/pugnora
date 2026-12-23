using UnityEngine;

namespace Pugnora.Game
{
    /// A light, two-sided cloth patch. Follow a ballistic arc, then let each
    /// strip reach the mat in sequence, keeping a few folds after touchdown.
    public sealed class Towel : MonoBehaviour
    {
        const int Across = 12, Along = 18;
        const int Count = (Across + 1) * (Along + 1);
        readonly Vector3[] points = new Vector3[Count*2];
        Mesh cloth;
        Material cotton;
        Vector3 start, travel;
        float time;

        public static Towel Toss(int corner, Vector3 near)
        {
            var go = new GameObject("Corner towel");
            var toss = go.AddComponent<Towel>();
            toss.start = Corners.Seat[corner] * 1.18f + Vector3.up * 1.65f;
            toss.travel = Vector3.ProjectOnPlane(near - toss.start,Vector3.up);
            toss.Build();
            toss.Pose(0);
            return toss;
        }

        void Build()
        {
            cloth = new Mesh { name="Cotton" };
            cloth.MarkDynamic();
            var triangles = new int[Across*Along*12];
            int k=0;
            for(int z=0;z<Along;z++)
            for(int x=0;x<Across;x++)
            {
                int a=z*(Across+1)+x, b=a+Across+1;
                triangles[k++]=a; triangles[k++]=b; triangles[k++]=a+1;
                triangles[k++]=b; triangles[k++]=b+1; triangles[k++]=a+1;
                a+=Count; b+=Count;
                triangles[k++]=a; triangles[k++]=a+1; triangles[k++]=b;
                triangles[k++]=b; triangles[k++]=a+1; triangles[k++]=b+1;
            }
            cloth.vertices=points; cloth.triangles=triangles;
            gameObject.AddComponent<MeshFilter>().sharedMesh=cloth;
            cotton=Bootstrap.M(new Color(.97f,.97f,.94f));
            cotton.SetFloat("_Glossiness",.02f);
            gameObject.AddComponent<MeshRenderer>().sharedMaterial=cotton;
        }

        void Update()
        {
            time += Time.deltaTime;
            Pose(time);
            if (time > 1.3f) enabled=false;
        }

        void Pose(float age)
        {
            var forward = travel.normalized;
            var right = Vector3.Cross(Vector3.up,forward);
            for(int z=0;z<=Along;z++)
            {
                float v=(float)z/Along-.5f;
                float t=Mathf.Max(0,age+v*.085f);
                float airborne=1-Mathf.SmoothStep(0,1,(t-.77f)/.23f);
                float height=Mathf.Max(.009f,start.y+2.64f*t-4.905f*t*t);
                float roll=airborne*(t*8+v*1.7f);
                var centre=start+travel*Mathf.Min(1,t/.94f)+forward*(v*.47f);
                centre.y=height;
                for(int x=0;x<=Across;x++)
                {
                    float u=(float)x/Across-.5f;
                    float fold=.022f+.019f*Mathf.Sin(u*14+v*6-age*9*airborne);
                    var p=centre + right*(u*.34f*Mathf.Cos(roll)) + forward*(u*.08f);
                    p.y=Mathf.Max(.008f,p.y+fold+u*.34f*Mathf.Sin(roll)+airborne*.074f*Mathf.Sin(v*9-age*14));
                    int i=z*(Across+1)+x; points[i]=points[Count+i]=p;
                }
            }
            cloth.vertices=points;
            cloth.RecalculateNormals(); cloth.RecalculateBounds();
        }

        void OnDestroy() { Destroy(cloth); Destroy(cotton); }
    }
}
