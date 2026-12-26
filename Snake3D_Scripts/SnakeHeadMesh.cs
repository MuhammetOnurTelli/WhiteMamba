using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Snake3D
{
    /// <summary>
    /// Yontulmuş gerçekçi engerek/piton başı: geniş çene yanakları, kaş çıkıntıları,
    /// burun delikleri, dikey yarık bebekli kehribar gözler, açılır alt çene ve çatallı dil.
    /// </summary>
    public class SnakeHeadMesh : MonoBehaviour
    {
        private Transform lowerJaw;
        private Transform tongue;
        private Transform leftFang;
        private Transform rightFang;
        private readonly List<Mesh> meshes = new List<Mesh>();
        private readonly List<Material> materials = new List<Material>();
        public bool TongueFlickedThisFrame { get; private set; }
        private bool wasInFlickWindow;
        private float currentMouth;

        public void Build(Material skinMat)
        {
            // Üst kafatası (elmas/engerek profil)
            var skullMesh = CreateSculptedSkull("ViperUpperSkull", false);
            meshes.Add(skullMesh);
            AddMeshPart("UpperSkull", transform, skullMesh, skinMat, Vector3.zero);

            // Alt çene (yeme yaklaşırken açılır)
            lowerJaw = new GameObject("LowerJawPivot").transform;
            lowerJaw.SetParent(transform, false);
            lowerJaw.localPosition = new Vector3(0f, -0.10f, -0.22f);
            var jawMesh = CreateSculptedSkull("ViperLowerJaw", true);
            meshes.Add(jawMesh);
            AddMeshPart("LowerJaw", lowerJaw, jawMesh, skinMat, new Vector3(0f, 0.10f, 0.22f));

            // Materyaller: kehribar iris, siyah dikey yarık bebek, koyu burun deliği, kıpkırmızı ıslak dil
            var irisMat = VisualFactory.CreateMaterial(new Color(0.92f, 0.62f, 0.10f), 0.18f, 0.96f, 0.1f);
            var pupilMat = VisualFactory.CreateMaterial(new Color(0.01f, 0.01f, 0.01f), 0f, 0.98f, 0f);
            var nostrilMat = VisualFactory.CreateMaterial(new Color(0.04f, 0.03f, 0.02f), 0f, 0.25f, 0f);
            var tongueMat = VisualFactory.CreateMaterial(new Color(0.76f, 0.07f, 0.15f), 0.08f, 0.85f, 0f);
            var fangMat = VisualFactory.CreateMaterial(new Color(0.96f, 0.94f, 0.86f), 0.05f, 0.88f, 0.04f);
            materials.Add(irisMat);
            materials.Add(pupilMat);
            materials.Add(nostrilMat);
            materials.Add(tongueMat);
            materials.Add(fangMat);

            // Gözler (kaş sırtının altında, hafif yana ve öne bakan keskin yırtıcı bakış)
            for (int side = -1; side <= 1; side += 2)
            {
                var eyeRoot = new GameObject(side < 0 ? "Eye_L" : "Eye_R").transform;
                eyeRoot.SetParent(transform, false);
                eyeRoot.localPosition = new Vector3(0.32f * side, 0.16f, 0.24f);
                eyeRoot.localRotation = Quaternion.Euler(0f, 48f * side, 0f);

                VisualFactory.Part(PrimitiveType.Sphere, "Iris", eyeRoot, Vector3.zero, new Vector3(0.19f, 0.19f, 0.16f), irisMat);
                // Dikey yarık bebek
                VisualFactory.Part(PrimitiveType.Sphere, "Pupil", eyeRoot, new Vector3(0f, 0f, 0.068f), new Vector3(0.042f, 0.155f, 0.06f), pupilMat);

                // Burun delikleri
                VisualFactory.Part(PrimitiveType.Sphere, "Nostril", transform,
                    new Vector3(0.12f * side, 0.075f, 0.62f), new Vector3(0.065f, 0.045f, 0.075f), nostrilMat);
            }

            // Çatallı dil
            tongue = new GameObject("Tongue").transform;
            tongue.SetParent(transform, false);
            tongue.localPosition = new Vector3(0f, -0.055f, 0.66f);
            VisualFactory.Part(PrimitiveType.Cylinder, "Stem", tongue,
                new Vector3(0f, 0f, 0.20f), new Vector3(0.042f, 0.20f, 0.022f), tongueMat)
                .transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            for (int side = -1; side <= 1; side += 2)
            {
                var fork = VisualFactory.Part(PrimitiveType.Cylinder, "Fork", tongue,
                    new Vector3(0.045f * side, 0f, 0.45f), new Vector3(0.026f, 0.11f, 0.018f), tongueMat);
                fork.transform.localRotation = Quaternion.Euler(90f, 26f * side, 0f);
            }
            tongue.localScale = Vector3.zero;

            // Üst damakta gizli fildişi zehir dişleri (saldırı/ağız açıldığında belirginleşir)
            leftFang = BuildFang("Fang_L", -1f, fangMat);
            rightFang = BuildFang("Fang_R", 1f, fangMat);
        }

        private Transform BuildFang(string fangName, float side, Material fangMat)
        {
            var pivot = new GameObject(fangName).transform;
            pivot.SetParent(transform, false);
            pivot.localPosition = new Vector3(0.145f * side, -0.075f, 0.47f);
            pivot.localRotation = Quaternion.Euler(-48f, 0f, 0f);

            var baseTooth = VisualFactory.Part(PrimitiveType.Capsule, "Base", pivot,
                new Vector3(0f, -0.065f, 0f), new Vector3(0.040f, 0.085f, 0.040f), fangMat);
            baseTooth.transform.localRotation = Quaternion.Euler(-8f, 0f, 3f * side);

            var tip = VisualFactory.Part(PrimitiveType.Cylinder, "Tip", pivot,
                new Vector3(0.004f * side, -0.145f, -0.018f), new Vector3(0.020f, 0.055f, 0.020f), fangMat);
            tip.transform.localRotation = Quaternion.Euler(-22f, 0f, 0f);

            pivot.localScale = new Vector3(1f, 0.35f, 1f);
            return pivot;
        }

        public void UpdateAnimations(float clock, float dt, float targetMouthOpen)
        {
            // Alt çene yumuşak açılma (yutma sırasında 49°'ye kadar çene kilidini açar)
            currentMouth = Mathf.Lerp(currentMouth, Mathf.Clamp(targetMouthOpen, 0f, 1.45f), 1f - Mathf.Exp(-10f * dt));
            if (lowerJaw != null)
                lowerJaw.localRotation = Quaternion.Euler(currentMouth * 34f, 0f, 0f);

            // Zehir dişleri: çene açıldığında öne dikleşip uzar, kapandığında damağa yatık kalır
            float fangDeploy = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.18f, 0.72f, currentMouth));
            float fangPitch = Mathf.Lerp(-58f, 10f, fangDeploy);
            Vector3 fangScale = new Vector3(1f, Mathf.Lerp(0.28f, 1.05f, fangDeploy), 1f);
            if (leftFang != null)
            {
                leftFang.localRotation = Quaternion.Euler(fangPitch, 0f, 0f);
                leftFang.localScale = fangScale;
            }
            if (rightFang != null)
            {
                rightFang.localRotation = Quaternion.Euler(fangPitch, 0f, 0f);
                rightFang.localScale = fangScale;
            }

            // Doğal çift titreşimli çatallı dil hareketi
            TongueFlickedThisFrame = false;
            if (tongue != null)
            {
                float period = 2.1f;
                float phase = clock % period;
                bool inFlick = phase < 0.36f;
                if (inFlick && !wasInFlickWindow) TongueFlickedThisFrame = true;
                wasInFlickWindow = inFlick;
                float flick = 0f;
                float nod = 0f;
                if (inFlick)
                {
                    float u = phase / 0.36f;
                    flick = Mathf.Sin(u * Mathf.PI);
                    nod = Mathf.Sin(u * Mathf.PI * 5f) * 14f;
                }
                else if (currentMouth > 0.35f)
                {
                    flick = 0.2f;
                }
                tongue.localScale = new Vector3(1f, 1f, flick);
                tongue.localRotation = Quaternion.Euler(nod, 0f, 0f);
            }
        }

        private static GameObject AddMeshPart(string name, Transform parent, Mesh mesh, Material mat, Vector3 localPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.On;
            mr.receiveShadows = true;
            return go;
        }

        private static Mesh CreateSculptedSkull(string meshName, bool isLowerJaw)
        {
            const int rings = 18;
            const int sectors = 24;
            var verts = new Vector3[(rings + 1) * (sectors + 1)];
            var uvs = new Vector2[verts.Length];
            var tris = new int[rings * sectors * 6];

            int vi = 0;
            for (int r = 0; r <= rings; r++)
            {
                // f: 0 = boyun arkası (-Z), 1 = burun ucu (+Z)
                float f = (float)r / rings;
                float theta = f * Mathf.PI;
                float zBase = -Mathf.Cos(theta); // [-1, 1]
                float sinT = Mathf.Sin(theta);

                // Engerek/piton belirgin zehir bezi yanakları + sivrilen burun profili
                float jawWidening = Mathf.Exp(-Mathf.Pow((f - 0.31f) / 0.23f, 2f)) * 0.28f;
                float snoutTaper = Mathf.Lerp(1.0f, 0.50f, Mathf.Pow(f, 1.48f));
                float width = (sinT * 0.48f + jawWidening * sinT) * (isLowerJaw ? 0.82f : 1.0f);
                if (f > 0.42f) width *= Mathf.Lerp(1.0f, snoutTaper, (f - 0.42f) / 0.58f);

                float height = sinT * (isLowerJaw ? 0.14f : 0.30f);
                float z = zBase * (isLowerJaw ? 0.62f : 0.72f) + (isLowerJaw ? 0.04f : 0.02f);

                for (int s = 0; s <= sectors; s++)
                {
                    float u = (float)s / sectors;
                    float ang = u * Mathf.PI * 2f;
                    float cx = Mathf.Cos(ang);
                    float sy = Mathf.Sin(ang);

                    float x = cx * width;
                    float y = sy * height;

                    if (isLowerJaw)
                    {
                        // Alt çene yalnızca alt yarıda kalın, üstte yassı
                        y = sy > 0f ? sy * 0.04f - 0.09f : sy * 0.15f - 0.09f;
                    }
                    else
                    {
                        // Üst kafatası: ağız çizgisinin altı düz, üstü kaslı ve kaş çıkıntılı
                        if (sy < -0.15f && f > 0.3f) y = -0.09f;
                        // Göz üstü belirgin kaş sırtları (supraorbital ridge)
                        float browZone = Mathf.Exp(-Mathf.Pow((f - 0.60f) / 0.13f, 2f));
                        float browSide = Mathf.Exp(-Mathf.Pow((Mathf.Abs(cx) - 0.72f) / 0.22f, 2f));
                        if (sy > 0.22f) y += browZone * browSide * 0.095f;
                        // Göz çukuru hafif oyuntusu
                        float socketZone = Mathf.Exp(-Mathf.Pow((f - 0.62f) / 0.10f, 2f));
                        float socketSide = Mathf.Exp(-Mathf.Pow((Mathf.Abs(cx) - 0.88f) / 0.18f, 2f));
                        if (sy > -0.1f && sy < 0.45f) x -= Mathf.Sign(cx) * socketZone * socketSide * 0.06f;
                        // Kafa tepesinde hafif yassılaşma
                        if (sy > 0.55f) y *= 0.88f;
                        // Burun ucunda hafif yukarı kıvrım
                        if (f > 0.78f && sy > 0f) y += (f - 0.78f) * 0.14f;
                    }

                    verts[vi] = new Vector3(x, y, z);
                    // Gövde ile uyumlu UV (pullar kafa sırtına kesintisiz otursun)
                    uvs[vi] = new Vector2(u, f * 0.42f);
                    vi++;
                }
            }

            int ti = 0;
            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < sectors; s++)
                {
                    int i0 = r * (sectors + 1) + s;
                    int i1 = i0 + 1;
                    int i2 = i0 + (sectors + 1);
                    int i3 = i2 + 1;
                    tris[ti++] = i0; tris[ti++] = i2; tris[ti++] = i1;
                    tris[ti++] = i1; tris[ti++] = i2; tris[ti++] = i3;
                }
            }

            var mesh = new Mesh { name = meshName };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        private void OnDestroy()
        {
            foreach (var m in meshes) if (m != null) Destroy(m);
            foreach (var m in materials) if (m != null) Destroy(m);
        }
    }
}
