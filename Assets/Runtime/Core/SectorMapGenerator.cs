using UnityEngine;

[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class SectorMapGenerator : MonoBehaviour
{
    public void Init(Mesh sharedMesh, Material mat)
    {
        GetComponent<MeshFilter>().sharedMesh = sharedMesh;
        GetComponent<MeshRenderer>().sharedMaterial = mat;
       // GetComponent<MeshCollider>().sharedMesh = sharedMesh;

       // gameObject.isStatic = true;
    }
}