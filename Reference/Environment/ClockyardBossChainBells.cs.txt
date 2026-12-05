using UnityEngine;

namespace MidnightMusicRoom
{
    // Authored overhead decoration only: no gameplay, audio, light or physics ownership.
    public static class ClockyardBossChainBells
    {
        public static void Attach(Transform upper)
        {
            if (!upper || upper.Find("Boss_ThreeBells_Suspended")) return;
            var source = Resources.Load<GameObject>("Clockyard/BossChainBellsV45/Prefabs/BossChainBells");
            if (!source) return;
            var instance = Object.Instantiate(source, upper, false);
            instance.name = "Boss_ThreeBells_Suspended";
            const float x = 71.2f, centerZ = 53.4f, height = 11.9f;
            float floor = ClockyardBossHallLayout.FloorY;
            instance.transform.localPosition = ClockyardBossHallLayout.Local(new Vector3(x, floor + height, centerZ));
            instance.transform.localRotation = Quaternion.Euler(0, 90, 0);
            instance.transform.localScale = Vector3.one * 1.45f;
            var iron = Resources.Load<Material>("Clockyard/DetailV1/Materials/CYDetail_Iron");
            // Connect the authored top eye and both chain ends to the existing shell.
            Support(instance.transform, new Vector3(x, floor + height, centerZ), new Vector3(x, floor + 12.98f, centerZ), iron);
            float endHeight = height - (.2573936f - .1744f) / .2573936f * 5.8f;
            float endSpan = .392f / .2573936f * 5.8f;
            Support(instance.transform, new Vector3(x, floor + endHeight, centerZ - endSpan), new Vector3(x, floor + endHeight, 43.5f), iron);
            Support(instance.transform, new Vector3(x, floor + endHeight, centerZ + endSpan), new Vector3(x, floor + endHeight, 63.3f), iron);
        }

        static void Support(Transform parent, Vector3 from, Vector3 to, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = "CeilingAnchor_NoCollision";
            var collider = go.GetComponent<Collider>();
            collider.enabled = false;
            Object.Destroy(collider);
            go.transform.SetParent(parent.parent, false);
            go.transform.localPosition = ClockyardBossHallLayout.Local((from + to) * .5f);
            go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, to - from);
            go.transform.localScale = new Vector3(.045f, Vector3.Distance(from, to) * .5f, .045f);
            // Parent without changing the measured world attachment points.
            go.transform.SetParent(parent, true);
            go.GetComponent<Renderer>().sharedMaterial = material;
        }
    }
}
