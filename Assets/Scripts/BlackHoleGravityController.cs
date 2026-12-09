using System;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Jobs;
using UnityEngine;

namespace BlackHolePhysics
{
    [ExecuteAlways]
    public class BlackHoleGravityController : MonoBehaviour
    {
        public Material blackHoleMaterial;

        public List<GameObject> immuneObjects = new List<GameObject>();
        public List<GameObject> noStretchObjects = new List<GameObject>();
        public List<GameObject> noCurveObjects = new List<GameObject>();
        public LayerMask noStretchLayers;
        public LayerMask noCurveLayers;
        public bool includeChildrenInExemptLists = true;

        public bool stretchAllSceneObjects = true;
        public bool stretchInEditMode = false;
        public float tidalStretchStrength = 4.5f;
        public float tidalFalloffExponent = 1.5f;
        public float maxStretchFactor = 10.0f;
        public bool preserveVolume = true;

        private static readonly int SchwarzschildRadiusId = Shader.PropertyToID("_SchwarzschildRadius");
        private static readonly int BlackHoleScaleId = Shader.PropertyToID("_BlackHoleScale");
        private static readonly int BHWorldPosId = Shader.PropertyToID("_BHWorldPos");
        private static readonly int BHSchwarzschildWorldId = Shader.PropertyToID("_BHSchwarzschildWorld");
        private static readonly int BHStretchParamsId = Shader.PropertyToID("_BHStretchParams");

        private sealed class TrackedEntry
        {
            public Renderer Renderer;
            public MeshFilter MeshFilter;
            public uint BaseRenderingLayerMask;
            public Vector3 BaseLocalScale;
            public bool HasCameraDescendant;
            public Mesh OriginalMesh;
            public Mesh RuntimeMesh;
            public NativeArray<Vector3> BaseVertsNative;
            public NativeArray<Vector3> BaseNormsNative;
            public NativeArray<Vector3> WorkVertsNative;
            public NativeArray<Vector3> WorkNormsNative;
            public bool HasNormals;
            public Vector3 UndeformedLocalCenter;
            public bool IsStretched;
            public bool NoStretch;
            public bool NoCurve;
        }

        private struct TidalVertexJob : IJobParallelFor
        {
            [ReadOnly] public NativeArray<Vector3> baseVerts;
            [ReadOnly] public NativeArray<Vector3> baseNorms;
            [WriteOnly] public NativeArray<Vector3> workVerts;
            [WriteOnly] public NativeArray<Vector3> workNorms;
            public Matrix4x4 localToWorld;
            public Matrix4x4 worldToLocal;
            public Vector3 bhPos;
            public Vector3 centerWorld;
            public float rsWorld;
            public float minR;
            public float tidalRef;
            public float tidalStretchStrength;
            public float tidalFalloffExponent;
            public float maxStretchFactor;
            public bool preserveVolume;
            public bool hasNormals;

            public void Execute(int i)
            {
                Vector3 vWorld = localToWorld.MultiplyPoint3x4(baseVerts[i]);
                Vector3 radial = vWorld - bhPos;
                float r = Mathf.Max(radial.magnitude, minR);
                Vector3 n = radial / r;

                float u = Mathf.Min(rsWorld / Mathf.Max(r, 1e-4f), 0.94f);
                float radialMetric = 1.0f / Mathf.Sqrt(Mathf.Max(1.0f - u, 0.06f));
                float tidalStrain = tidalStretchStrength * Mathf.Pow(tidalRef / Mathf.Max(r, 1e-4f), tidalFalloffExponent) * radialMetric;
                float cap = Mathf.Max(maxStretchFactor - 1.0f, 0.01f);
                float lambdaParallel = 1.0f + cap * (float)Math.Tanh(tidalStrain / cap);
                float lambdaPerp = preserveVolume ? 1.0f / Mathf.Sqrt(lambdaParallel) : 1.0f;

                Vector3 offset = vWorld - centerWorld;
                float dPar = Vector3.Dot(offset, n);
                Vector3 dPerp = offset - dPar * n;
                Vector3 deformedWorld = centerWorld + n * (dPar * lambdaParallel) + dPerp * lambdaPerp;
                workVerts[i] = worldToLocal.MultiplyPoint3x4(deformedWorld);

                if (hasNormals)
                {
                    Vector3 nWorld = localToWorld.MultiplyVector(baseNorms[i]);
                    float nPar = Vector3.Dot(nWorld, n);
                    Vector3 nPerp = nWorld - nPar * n;
                    Vector3 invTransposeN = n * (nPar / lambdaParallel) + nPerp / lambdaPerp;
                    Vector3 nLocal = worldToLocal.MultiplyVector(invTransposeN);
                    workNorms[i] = nLocal.sqrMagnitude > 1e-8f ? nLocal.normalized : baseNorms[i];
                }
            }
        }

        private readonly List<TrackedEntry> _pendingVertexEntries = new List<TrackedEntry>();
        private readonly List<JobHandle> _pendingJobs = new List<JobHandle>();

        private readonly Dictionary<Renderer, TrackedEntry> _tracked = new Dictionary<Renderer, TrackedEntry>();
        private readonly HashSet<GameObject> _noStretchSet = new HashSet<GameObject>();
        private readonly HashSet<GameObject> _noCurveSet = new HashSet<GameObject>();
        private readonly List<Renderer> _staleKeys = new List<Renderer>();
        private float _nextScanTime;

        private void OnEnable()
        {
            EnsureMaterialReference();
            RefreshSceneObjects();
            SyncImmunityAndGlobals();
        }

        private void OnDisable()
        {
            RestoreAllTrackedObjects();
        }

        private void OnDestroy()
        {
            RestoreAllTrackedObjects();
        }

        private void OnValidate()
        {
            tidalStretchStrength = Mathf.Max(0.0f, tidalStretchStrength);
            tidalFalloffExponent = Mathf.Clamp(tidalFalloffExponent, 0.25f, 4.0f);
            maxStretchFactor = Mathf.Clamp(maxStretchFactor, 1.0f, 40.0f);

            if (isActiveAndEnabled)
            {
                EnsureMaterialReference();
                RefreshSceneObjects();
                SyncImmunityAndGlobals();
            }
        }

        private void LateUpdate()
        {
            EnsureMaterialReference();

            if (Time.realtimeSinceStartup >= _nextScanTime)
            {
                RefreshSceneObjects();
                _nextScanTime = Time.realtimeSinceStartup + 0.5f;
            }

            SyncImmunityAndGlobals();
            ApplyTidalStretching();
        }

        public void RefreshSceneObjects()
        {
            Renderer[] allRenderers = FindObjectsByType<Renderer>();
            HashSet<Renderer> activeSet = new HashSet<Renderer>();

            for (int i = 0; i < allRenderers.Length; i++)
            {
                Renderer rend = allRenderers[i];
                if (ShouldIgnoreRenderer(rend))
                {
                    continue;
                }

                activeSet.Add(rend);
                if (!_tracked.ContainsKey(rend))
                {
                    MeshFilter mf = rend.GetComponent<MeshFilter>();
                    Mesh sharedMesh = mf ? mf.sharedMesh : default;
                    Vector3 center = sharedMesh ? sharedMesh.bounds.center : Vector3.zero;

                    TrackedEntry entry = new TrackedEntry
                    {
                        Renderer = rend,
                        MeshFilter = mf,
                        BaseRenderingLayerMask = rend.renderingLayerMask &
                            ~(BlackHoleGravityFeature.NoCurveRenderingLayerBit | BlackHoleGravityFeature.NoStretchRenderingLayerBit),
                        BaseLocalScale = rend.transform.localScale,
                        HasCameraDescendant = rend.GetComponentInChildren<Camera>(true),
                        OriginalMesh = sharedMesh,
                        UndeformedLocalCenter = center
                    };
                    _tracked.Add(rend, entry);
                }
            }

            _staleKeys.Clear();
            foreach (KeyValuePair<Renderer, TrackedEntry> kvp in _tracked)
            {
                if (!kvp.Key || !activeSet.Contains(kvp.Key))
                {
                    _staleKeys.Add(kvp.Key);
                }
            }

            for (int i = 0; i < _staleKeys.Count; i++)
            {
                Renderer key = _staleKeys[i];
                RestoreEntry(_tracked[key]);
                _tracked.Remove(key);
            }
        }

        private bool ShouldIgnoreRenderer(Renderer rend)
        {
            if (rend.gameObject == gameObject || rend.transform.IsChildOf(transform))
            {
                return true;
            }

            return rend.GetComponentInParent<Canvas>();
        }

        private void EnsureMaterialReference()
        {
            if (!blackHoleMaterial)
            {
                Renderer selfRenderer = GetComponent<Renderer>();
                blackHoleMaterial = selfRenderer.sharedMaterial;
            }
        }

        private void SyncImmunityAndGlobals()
        {
            _noStretchSet.Clear();
            _noCurveSet.Clear();

            AddObjectListToSet(immuneObjects, _noStretchSet);
            AddObjectListToSet(immuneObjects, _noCurveSet);
            AddObjectListToSet(noStretchObjects, _noStretchSet);
            AddObjectListToSet(noCurveObjects, _noCurveSet);

            GravityExemptObject[] exemptComponents = FindObjectsByType<GravityExemptObject>();
            for (int i = 0; i < exemptComponents.Length; i++)
            {
                GravityExemptObject exempt = exemptComponents[i];
                if (!exempt.isActiveAndEnabled)
                {
                    continue;
                }

                if (exempt.preventStretch)
                {
                    AddHierarchyToSet(exempt.gameObject, exempt.includeChildren, _noStretchSet);
                }

                if (exempt.preventGravityCurve)
                {
                    AddHierarchyToSet(exempt.gameObject, exempt.includeChildren, _noCurveSet);
                }
            }

            foreach (KeyValuePair<Renderer, TrackedEntry> kvp in _tracked)
            {
                Renderer rend = kvp.Key;
                TrackedEntry entry = kvp.Value;

                int layerBit = 1 << rend.gameObject.layer;
                bool noStretch = _noStretchSet.Contains(rend.gameObject) || (noStretchLayers.value & layerBit) != 0;
                bool noCurve = _noCurveSet.Contains(rend.gameObject) || (noCurveLayers.value & layerBit) != 0;

                entry.NoStretch = noStretch;
                entry.NoCurve = noCurve;

                uint desiredMask = entry.BaseRenderingLayerMask;
                if (noCurve)
                {
                    desiredMask |= BlackHoleGravityFeature.NoCurveRenderingLayerBit;
                }
                if (noStretch)
                {
                    desiredMask |= BlackHoleGravityFeature.NoStretchRenderingLayerBit;
                }

                if (rend.renderingLayerMask != desiredMask)
                {
                    rend.renderingLayerMask = desiredMask;
                }
            }

            float rsWorld = GetSchwarzschildRadiusWorld();
            Shader.SetGlobalVector(BHWorldPosId, transform.position);
            Shader.SetGlobalFloat(BHSchwarzschildWorldId, rsWorld);
            Shader.SetGlobalVector(BHStretchParamsId, new Vector4(
                tidalStretchStrength,
                tidalFalloffExponent,
                maxStretchFactor,
                preserveVolume ? 1.0f : 0.0f));
        }

        private void AddObjectListToSet(List<GameObject> source, HashSet<GameObject> target)
        {
            for (int i = 0; i < source.Count; i++)
            {
                GameObject go = source[i];
                AddHierarchyToSet(go, includeChildrenInExemptLists, target);
            }
        }

        private static void AddHierarchyToSet(GameObject root, bool includeChildren, HashSet<GameObject> target)
        {
            target.Add(root);
            if (!includeChildren)
            {
                return;
            }

            Transform[] children = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < children.Length; i++)
            {
                target.Add(children[i].gameObject);
            }
        }

        private void ApplyTidalStretching()
        {
            bool shouldStretch = stretchAllSceneObjects && (Application.isPlaying || stretchInEditMode);
            float rsWorld = GetSchwarzschildRadiusWorld();
            Vector3 bhPos = transform.position;

            _pendingVertexEntries.Clear();
            _pendingJobs.Clear();

            foreach (KeyValuePair<Renderer, TrackedEntry> kvp in _tracked)
            {
                Renderer rend = kvp.Key;
                TrackedEntry entry = kvp.Value;

                if (!shouldStretch || entry.NoStretch || entry.HasCameraDescendant)
                {
                    if (entry.IsStretched)
                    {
                        RestoreTransformAndMesh(entry);
                    }
                    continue;
                }

                if (entry.MeshFilter && entry.OriginalMesh && entry.OriginalMesh.isReadable)
                {
                    JobHandle handle = ScheduleVertexTidalStretch(entry, bhPos, rsWorld);
                    _pendingVertexEntries.Add(entry);
                    _pendingJobs.Add(handle);
                }
                else
                {
                    ApplyTransformTidalStretch(entry, bhPos, rsWorld);
                }
            }

            for (int i = 0; i < _pendingJobs.Count; i++)
            {
                _pendingJobs[i].Complete();
                TrackedEntry entry = _pendingVertexEntries[i];
                entry.RuntimeMesh.SetVertices(entry.WorkVertsNative);
                if (entry.HasNormals)
                {
                    entry.RuntimeMesh.SetNormals(entry.WorkNormsNative);
                }
                entry.RuntimeMesh.RecalculateBounds();
                entry.IsStretched = true;
            }
        }

        private JobHandle ScheduleVertexTidalStretch(TrackedEntry entry, Vector3 bhPos, float rsWorld)
        {
            if (!entry.RuntimeMesh)
            {
                entry.RuntimeMesh = Instantiate(entry.OriginalMesh);
                entry.RuntimeMesh.name = entry.OriginalMesh.name + "_TidalStretch";
                entry.RuntimeMesh.hideFlags = HideFlags.DontSave;

                Vector3[] baseVerts = entry.OriginalMesh.vertices;
                Vector3[] baseNorms = entry.OriginalMesh.normals;
                int count = baseVerts.Length;
                entry.HasNormals = baseNorms.Length == count;

                entry.BaseVertsNative = new NativeArray<Vector3>(baseVerts, Allocator.Persistent);
                entry.WorkVertsNative = new NativeArray<Vector3>(count, Allocator.Persistent);
                if (entry.HasNormals)
                {
                    entry.BaseNormsNative = new NativeArray<Vector3>(baseNorms, Allocator.Persistent);
                    entry.WorkNormsNative = new NativeArray<Vector3>(count, Allocator.Persistent);
                }
                else
                {
                    entry.BaseNormsNative = new NativeArray<Vector3>(0, Allocator.Persistent);
                    entry.WorkNormsNative = new NativeArray<Vector3>(0, Allocator.Persistent);
                }

                entry.MeshFilter.sharedMesh = entry.RuntimeMesh;
            }

            Transform tr = entry.Renderer.transform;
            TidalVertexJob job = new TidalVertexJob
            {
                baseVerts = entry.BaseVertsNative,
                baseNorms = entry.BaseNormsNative,
                workVerts = entry.WorkVertsNative,
                workNorms = entry.WorkNormsNative,
                localToWorld = tr.localToWorldMatrix,
                worldToLocal = tr.worldToLocalMatrix,
                bhPos = bhPos,
                centerWorld = tr.TransformPoint(entry.UndeformedLocalCenter),
                rsWorld = rsWorld,
                minR = Mathf.Max(rsWorld * 0.35f, 0.01f),
                tidalRef = Mathf.Max(rsWorld * 2.5f, 0.05f),
                tidalStretchStrength = tidalStretchStrength,
                tidalFalloffExponent = tidalFalloffExponent,
                maxStretchFactor = maxStretchFactor,
                preserveVolume = preserveVolume,
                hasNormals = entry.HasNormals
            };

            return job.Schedule(entry.BaseVertsNative.Length, 64);
        }

        private void ApplyTransformTidalStretch(TrackedEntry entry, Vector3 bhPos, float rsWorld)
        {
            Transform tr = entry.Renderer.transform;
            if (!entry.IsStretched)
            {
                entry.BaseLocalScale = tr.localScale;
            }

            Vector3 radialWorld = tr.position - bhPos;
            float r = Mathf.Max(radialWorld.magnitude, Mathf.Max(rsWorld * 0.35f, 0.01f));
            float tidalRef = Mathf.Max(rsWorld * 2.5f, 0.05f);

            float lambdaParallel = ComputeLambdaParallel(r, rsWorld, tidalRef);
            float lambdaPerp = preserveVolume ? 1.0f / Mathf.Sqrt(lambdaParallel) : 1.0f;

            Vector3 dirLocal = tr.InverseTransformDirection(radialWorld / r);
            if (dirLocal.sqrMagnitude < 1e-6f)
            {
                dirLocal = Vector3.forward;
            }
            dirLocal.Normalize();

            float sx = lambdaPerp + (lambdaParallel - lambdaPerp) * (dirLocal.x * dirLocal.x);
            float sy = lambdaPerp + (lambdaParallel - lambdaPerp) * (dirLocal.y * dirLocal.y);
            float sz = lambdaPerp + (lambdaParallel - lambdaPerp) * (dirLocal.z * dirLocal.z);

            tr.localScale = Vector3.Scale(entry.BaseLocalScale, new Vector3(sx, sy, sz));
            entry.IsStretched = true;
        }

        private float ComputeLambdaParallel(float r, float rsWorld, float tidalRef)
        {
            float u = Mathf.Min(rsWorld / Mathf.Max(r, 1e-4f), 0.94f);
            float radialMetric = 1.0f / Mathf.Sqrt(Mathf.Max(1.0f - u, 0.06f));
            float tidalStrain = tidalStretchStrength * Mathf.Pow(tidalRef / Mathf.Max(r, 1e-4f), tidalFalloffExponent) * radialMetric;

            float cap = Mathf.Max(maxStretchFactor - 1.0f, 0.01f);
            return 1.0f + cap * (float)Math.Tanh(tidalStrain / cap);
        }

        private float GetSchwarzschildRadiusWorld()
        {
            float scaleMax = Mathf.Max(transform.lossyScale.x, Mathf.Max(transform.lossyScale.y, transform.lossyScale.z));
            if (blackHoleMaterial.HasProperty(SchwarzschildRadiusId))
            {
                float rs = blackHoleMaterial.GetFloat(SchwarzschildRadiusId);
                float bhScale = blackHoleMaterial.HasProperty(BlackHoleScaleId)
                    ? blackHoleMaterial.GetFloat(BlackHoleScaleId)
                    : 1.0f;
                return Mathf.Max(rs * bhScale * scaleMax, 0.01f);
            }

            return Mathf.Max(0.05f * scaleMax, 0.01f);
        }

        private void RestoreAllTrackedObjects()
        {
            foreach (KeyValuePair<Renderer, TrackedEntry> kvp in _tracked)
            {
                RestoreEntry(kvp.Value);
            }
            _tracked.Clear();
        }

        private static void RestoreEntry(TrackedEntry entry)
        {
            RestoreTransformAndMesh(entry);
            entry.Renderer.renderingLayerMask = entry.BaseRenderingLayerMask;
        }

        private static void RestoreTransformAndMesh(TrackedEntry entry)
        {
            if (entry.MeshFilter && entry.OriginalMesh && entry.RuntimeMesh)
            {
                entry.MeshFilter.sharedMesh = entry.OriginalMesh;
            }

            if (entry.RuntimeMesh)
            {
                if (Application.isPlaying)
                {
                    Destroy(entry.RuntimeMesh);
                }
                else
                {
                    DestroyImmediate(entry.RuntimeMesh);
                }
            }

            if (entry.BaseVertsNative.IsCreated) entry.BaseVertsNative.Dispose();
            if (entry.BaseNormsNative.IsCreated) entry.BaseNormsNative.Dispose();
            if (entry.WorkVertsNative.IsCreated) entry.WorkVertsNative.Dispose();
            if (entry.WorkNormsNative.IsCreated) entry.WorkNormsNative.Dispose();

            if (entry.IsStretched && entry.BaseLocalScale != Vector3.zero)
            {
                entry.Renderer.transform.localScale = entry.BaseLocalScale;
            }

            entry.IsStretched = false;
        }
    }
}
