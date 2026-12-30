using UnityEngine;

namespace IronTreads.Runtime.Vision
{
    /// <summary>
    /// Procedural 2.5D radial sight-envelope mesh centered on the player tank, clipped against cover walls
    /// at 10 Hz so the player can read Fog of War sightlines immediately from the top-down view.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class VisionConeOverlay : MonoBehaviour
    {
        public Transform targetTank;
        public float sightRadius = 32f;
        [Range(16, 72)] public int raySegments = 48;
        public float refreshInterval = 0.10f;
        public float groundElevation = 0.07f;
        public LayerMask occlusionMask = ~0;

        private Mesh _mesh;
        private Vector3[] _vertices;
        private int[] _triangles;
        private float _timer;

        private void Awake()
        {
            _mesh = new Mesh { name = "VisionEnvelopeMesh" };
            _mesh.MarkDynamic();
            GetComponent<MeshFilter>().sharedMesh = _mesh;

            _vertices = new Vector3[raySegments + 1];
            _triangles = new int[raySegments * 3];

            for (int i = 0; i < raySegments; i++)
            {
                int next = (i + 1) % raySegments;
                _triangles[i * 3] = 0;
                _triangles[i * 3 + 1] = i + 1;
                _triangles[i * 3 + 2] = next + 1;
            }
        }

        private void LateUpdate()
        {
            if (targetTank == null)
            {
                return;
            }

            transform.position = new Vector3(targetTank.position.x, groundElevation, targetTank.position.z);

            _timer -= Time.deltaTime;
            if (_timer > 0f)
            {
                return;
            }
            _timer = refreshInterval;

            RebuildVisionMesh();
        }

        private void RebuildVisionMesh()
        {
            Vector3 castOrigin = new Vector3(targetTank.position.x, 1.0f, targetTank.position.z);
            _vertices[0] = Vector3.zero;

            float stepRad = (Mathf.PI * 2f) / raySegments;
            for (int i = 0; i < raySegments; i++)
            {
                float rad = i * stepRad;
                Vector3 dir = new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad));
                float dist = sightRadius;

                if (Physics.Raycast(castOrigin, dir, out RaycastHit hit, sightRadius, occlusionMask, QueryTriggerInteraction.Ignore))
                {
                    if (hit.collider != null && hit.collider.transform.root != targetTank.root)
                    {
                        dist = hit.distance;
                    }
                }

                _vertices[i + 1] = dir * dist;
            }

            _mesh.vertices = _vertices;
            _mesh.triangles = _triangles;
            _mesh.RecalculateBounds();
        }
    }
}
