var mesh=CatchDoll.World.PlushMeshFactory.Get(0,0);var v=mesh.vertices;var c=mesh.colors;float z=0;int count=0;
for(int i=0;i<v.Length;i++)if(v[i].y>.4f&&c[i].r<.15f&&c[i].g<.15f&&c[i].b<.2f){z+=v[i].z;count++;}
z/=UnityEngine.Mathf.Max(1,count);var face=UnityEngine.Quaternion.Euler(90,0,0)*new UnityEngine.Vector3(0,0,z);
return (face.y>.3f?"PASS":"FAIL")+" 躺放娃娃面部朝向：深色五官平均局部z="+z.ToString("F3")+",旋转90度后高度偏移="+face.y.ToString("F3")+"；预期朝上。仅检查渲染网格，不修改刚体与碰撞体。";
