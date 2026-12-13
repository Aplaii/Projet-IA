using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using TMPro;

public class PuzzleZone : MonoBehaviour
{
    [Header("Zone")]
    [SerializeField] float zoneSize = 3f;
    [SerializeField] float depth = 0.10f;
    [SerializeField] float cellSize = 0.02f;
    [SerializeField] float minPieceSize = 0.25f;
    [SerializeField] float maxPieceSize = 0.7f;
    [SerializeField] int maxShapes = 3;

    [Header("Barrière")]
    [SerializeField] float barrierHeight = 2f;
    [SerializeField] float railHeight = 0.4f;
    [SerializeField] string barrierLayer = "PlayerBarrier";
    [SerializeField] string shapeLayer = "Shapes";

    [Header("Matériaux")]
    [SerializeField] Material platformMaterial;
    [SerializeField] Material targetMaterial;
    [SerializeField] Material railMaterial;

    [Header("Interface")]
    [SerializeField] TMP_Text scoreText;
    [SerializeField] Button newShapeButton;
    [SerializeField] float scoreInterval = 0.25f;

    int n;
    float half;
    bool[,] inside;


    readonly List<Vector2Int> insideCells = new List<Vector2Int>();
    readonly List<GameObject> generated = new List<GameObject>();
    readonly HashSet<GameObject> shapesInHole = new HashSet<GameObject>();
    readonly Collider[] buffer = new Collider[16];
    float timer;
    float best;

    void OnEnable()  { if (newShapeButton) newShapeButton.onClick.AddListener(NewRound); }
    void OnDisable() { if (newShapeButton) newShapeButton.onClick.RemoveListener(NewRound); }

    void Start() => BuildZone();

    void Update()
    {
        timer += Time.deltaTime;
        if (timer < scoreInterval) return;
        timer = 0f;
        ComputeScore();
    }

    public void NewRound()
    {
        int mask = LayerMask.GetMask(shapeLayer);
        if (mask != 0)
        {
            Vector3 center = transform.TransformPoint(new Vector3(0f, barrierHeight * 0.5f, 0f));
            Vector3 halfExtents = new Vector3(zoneSize * 0.5f, barrierHeight * 0.5f, zoneSize * 0.5f);
            foreach (Collider col in Physics.OverlapBox(center, halfExtents, transform.rotation, mask, QueryTriggerInteraction.Ignore))
            Destroy(col.attachedRigidbody ? col.attachedRigidbody.gameObject : col.gameObject);
        }

        best = 0f;
        BuildZone();
    }

    void BuildZone()
    {
        foreach (GameObject go in generated) if (go) Destroy(go);
        generated.Clear();

        n = Mathf.Max(1, Mathf.RoundToInt(zoneSize / cellSize));
        half = n * cellSize * 0.5f;

        Shape shape = RandomShape();
        inside = new bool[n, n];
        insideCells.Clear();
        for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
            {
                inside[i, j] = shape.Contains(new Vector2(CellCenter(i), CellCenter(j)));
                if (inside[i, j]) insideCells.Add(new Vector2Int(i, j));
            }

        BuildPlatform();
        BuildTarget();
        BuildRails();
        BuildBarrier();
    }

    class Shape
    {
        public readonly List<List<Vector2>> solids = new List<List<Vector2>>();

        public bool Contains(Vector2 p)
        {
            foreach (var poly in solids) if (PointInPolygon(poly, p)) return true;
            return false;
        }
    }

    struct Piece
    {
        public List<Vector2> outline;
        public float inner;
    }

    Shape RandomShape()
    {
        var shape = new Shape();
        var centers = new List<Vector2>();
        var radii = new List<float>();

        int count = Random.Range(1, maxShapes + 1);
        for (int p = 0; p < count; p++)
        {
            Piece piece = RandomPiece();

            Vector2 center = Vector2.zero;
            if (p > 0)
            {
                int other = Random.Range(0, p);
                float angle = Random.Range(0f, Mathf.PI * 2f);
                float dist = (radii[other] + piece.inner) * Random.Range(0.6f, 0.95f);
                center = centers[other] + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * dist;
            }

            float yaw = Random.Range(0f, 360f) * Mathf.Deg2Rad;
            for (int k = 0; k < piece.outline.Count; k++)
                piece.outline[k] = Rotate(piece.outline[k], yaw) + center;

            shape.solids.Add(piece.outline);
            centers.Add(center);
            radii.Add(piece.inner);
        }

        Vector2 min = Vector2.positiveInfinity, max = Vector2.negativeInfinity;
        foreach (var poly in shape.solids)
            foreach (var p in poly) { min = Vector2.Min(min, p); max = Vector2.Max(max, p); }
        Vector2 middle = (min + max) * 0.5f;

        float turn = Random.Range(0f, 360f) * Mathf.Deg2Rad;
        float maxRadius = 0f;
        foreach (var poly in shape.solids)
            for (int k = 0; k < poly.Count; k++)
            {
                poly[k] = Rotate(poly[k] - middle, turn);
                maxRadius = Mathf.Max(maxRadius, poly[k].magnitude);
            }

        float limit = zoneSize * 0.5f - 0.3f;
        if (maxRadius > limit)
        {
            float scale = limit / maxRadius;
            foreach (var poly in shape.solids)
                for (int k = 0; k < poly.Count; k++) poly[k] *= scale;
        }

        return shape;
    }

    Piece RandomPiece()
    {
        float Size() => Random.Range(minPieceSize, maxPieceSize);

        switch (Random.Range(0, 6))
        {
            case 0:
            {
                float c = Size();
                return new Piece { outline = Rect(c, c), inner = c * 0.5f };
            }
            case 1:
            {
                float w = Size(), d = Size() * Random.Range(0.35f, 0.7f);
                return new Piece { outline = Rect(w, d), inner = Mathf.Min(w, d) * 0.5f };
            }
            case 2:
            {
                float r = Size() * 0.5f;
                return new Piece { outline = Disc(r), inner = r };
            }
            case 3:
            {
                float r = Size() * 0.5f;
                return new Piece { outline = Disc(r), inner = r };
            }
            case 4:
            {
                float side = Size() * 1.2f;
                return new Piece { outline = Triangle(side), inner = side / (2f * Mathf.Sqrt(3f)) };
            }
            default:
            {
                float l = Size(), d = Size() * Random.Range(0.3f, 0.6f);
                return new Piece { outline = Rect(l, d), inner = Mathf.Min(l, d) * 0.5f };
            }
        }
    }

    static Vector2 Rotate(Vector2 p, float angle)
    {
        float cos = Mathf.Cos(angle), sin = Mathf.Sin(angle);
        return new Vector2(p.x * cos - p.y * sin, p.x * sin + p.y * cos);
    }

    static List<Vector2> Rect(float width, float length)
    {
        float x = width * 0.5f, y = length * 0.5f;
        return new List<Vector2> { new Vector2(-x, -y), new Vector2(-x, y), new Vector2(x, y), new Vector2(x, -y) };
    }

    static List<Vector2> Triangle(float side)
    {
        float r = side / Mathf.Sqrt(3f);
        var p = new List<Vector2>(3);
        for (int k = 0; k < 3; k++)
        {
            float a = Mathf.PI * 0.5f + k * Mathf.PI * 2f / 3f;
            p.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r);
        }
        return p;
    }

    static List<Vector2> Disc(float radius, int segments = 40)
    {
        var p = new List<Vector2>(segments);
        for (int k = 0; k < segments; k++)
        {
            float a = k * Mathf.PI * 2f / segments;
            p.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius);
        }
        return p;
    }

    static bool PointInPolygon(List<Vector2> poly, Vector2 pt)
    {
        bool result = false;
        for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
        {
            if ((poly[i].y > pt.y) != (poly[j].y > pt.y) &&
                pt.x < (poly[j].x - poly[i].x) * (pt.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)
                result = !result;
        }
        return result;
    }

    float Edge(int k) => -half + k * cellSize;
    float CellCenter(int k) => -half + (k + 0.5f) * cellSize;
    bool In(int i, int j) => i >= 0 && j >= 0 && i < n && j < n && inside[i, j];

    void ForEachHoleEdge(System.Action<Vector3, Vector3, Vector3> f)
    {
        for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
            {
                if (inside[i, j]) continue;
                if (In(i + 1, j)) f(new Vector3(Edge(i + 1), 0f, Edge(j)), new Vector3(Edge(i + 1), 0f, Edge(j + 1)), Vector3.right);
                if (In(i - 1, j)) f(new Vector3(Edge(i), 0f, Edge(j)), new Vector3(Edge(i), 0f, Edge(j + 1)), Vector3.left);
                if (In(i, j + 1)) f(new Vector3(Edge(i), 0f, Edge(j + 1)), new Vector3(Edge(i + 1), 0f, Edge(j + 1)), Vector3.forward);
                if (In(i, j - 1)) f(new Vector3(Edge(i), 0f, Edge(j)), new Vector3(Edge(i + 1), 0f, Edge(j)), Vector3.back);
            }
    }

    void BuildPlatform()
    {
        var v = new List<Vector3>();
        var t = new List<int>();

        for (int j = 0; j < n; j++)
        {
            int i = 0;
            while (i < n)
            {
                if (inside[i, j]) { i++; continue; }
                int start = i;
                while (i < n && !inside[i, j]) i++;
                float x0 = Edge(start), x1 = Edge(i), z0 = Edge(j), z1 = Edge(j + 1);
                AddQuad(v, t, new Vector3(x0, depth, z0), new Vector3(x0, depth, z1),
                              new Vector3(x1, depth, z1), new Vector3(x1, depth, z0), Vector3.up);
            }
        }

        ForEachHoleEdge((p0, p1, normal) => AddWall(v, t, p0, p1, 0f, depth, normal));

        AddWall(v, t, new Vector3(-half, 0, -half), new Vector3(half, 0, -half), 0f, depth, Vector3.back);
        AddWall(v, t, new Vector3(half, 0, -half), new Vector3(half, 0, half), 0f, depth, Vector3.right);
        AddWall(v, t, new Vector3(half, 0, half), new Vector3(-half, 0, half), 0f, depth, Vector3.forward);
        AddWall(v, t, new Vector3(-half, 0, half), new Vector3(-half, 0, -half), 0f, depth, Vector3.left);

        MakeMeshObject("Platform", v, t, platformMaterial, true);
    }

    void BuildTarget()
    {
        var v = new List<Vector3>();
        var t = new List<int>();
        const float y = 0.003f;

        for (int j = 0; j < n; j++)
        {
            int i = 0;
            while (i < n)
            {
                if (!inside[i, j]) { i++; continue; }
                int start = i;
                while (i < n && inside[i, j]) i++;
                float x0 = Edge(start), x1 = Edge(i), z0 = Edge(j), z1 = Edge(j + 1);
                AddQuad(v, t, new Vector3(x0, y, z0), new Vector3(x0, y, z1),
                              new Vector3(x1, y, z1), new Vector3(x1, y, z0), Vector3.up);
            }
        }

        MakeMeshObject("TargetShape", v, t, targetMaterial, false);
    }

    void BuildRails()
    {
        var v = new List<Vector3>();
        var t = new List<int>();
        ForEachHoleEdge((p0, p1, normal) =>
        {
            AddWall(v, t, p0, p1, depth, depth + railHeight, normal);
            AddWall(v, t, p0, p1, depth, depth + railHeight, -normal);
        });
        MakeMeshObject("Rails", v, t, railMaterial, false);
    }

    void BuildBarrier()
    {
        var go = new GameObject("Barrier");
        go.transform.SetParent(transform, false);
        int layer = LayerMask.NameToLayer(barrierLayer);
        if (layer >= 0) go.layer = layer;
        else Debug.LogWarning($"Calque {barrierLayer} introuvable : la barrière bloquera aussi les formes.");
        generated.Add(go);

        int band = Mathf.Max(1, Mathf.RoundToInt(0.1f / cellSize));
        for (int j0 = 0; j0 < n; j0 += band)
        {
            int j1 = Mathf.Min(n, j0 + band);
            int i = 0;
            while (i < n)
            {
                if (!AnyInside(i, j0, j1)) { i++; continue; }
                int start = i;
                while (i < n && AnyInside(i, j0, j1)) i++;

                var box = go.AddComponent<BoxCollider>();
                float x0 = Edge(start), x1 = Edge(i), z0 = Edge(j0), z1 = Edge(j1);
                box.center = new Vector3((x0 + x1) * 0.5f, barrierHeight * 0.5f, (z0 + z1) * 0.5f);
                box.size = new Vector3(x1 - x0, barrierHeight, z1 - z0);
            }
        }
    }

    bool AnyInside(int i, int j0, int j1)
    {
        for (int j = j0; j < j1; j++) if (inside[i, j]) return true;
        return false;
    }

    void ComputeScore()
    {
        if (scoreText == null || insideCells.Count == 0) return;

        int mask = LayerMask.GetMask(shapeLayer);
        int filled = 0;
        shapesInHole.Clear();
        Vector3 halfCell = new Vector3(cellSize * 0.45f, depth * 0.45f, cellSize * 0.45f);

        foreach (Vector2Int c in insideCells)
        {
            Vector3 center = transform.TransformPoint(new Vector3(CellCenter(c.x), depth * 0.5f, CellCenter(c.y)));
            int count = Physics.OverlapBoxNonAlloc(center, halfCell, buffer, transform.rotation, mask, QueryTriggerInteraction.Ignore);
            if (count == 0) continue;

            filled++;
            for (int k = 0; k < count; k++)
                shapesInHole.Add(buffer[k].attachedRigidbody ? buffer[k].attachedRigidbody.gameObject : buffer[k].gameObject);
        }

        float percent = 100f * filled / insideCells.Count;
        int shapes = shapesInHole.Count;

        if (shapes <= maxShapes)
        {
            best = Mathf.Max(best, percent);
            scoreText.text = $"Remplissage : {percent:0} %\nFormes : {shapes} / {maxShapes}\nMeilleur : {best:0} %";
        }
        else
        {
            scoreText.text = $"Trop de formes : {shapes} / {maxShapes}\nRetire-en {shapes - maxShapes}\nMeilleur : {best:0} %";
        }
    }

    void AddWall(List<Vector3> v, List<int> t, Vector3 p0, Vector3 p1, float y0, float y1, Vector3 normal)
    {
        AddQuad(v, t, p0 + Vector3.up * y0, p0 + Vector3.up * y1, p1 + Vector3.up * y1, p1 + Vector3.up * y0, normal);
    }

    static void AddQuad(List<Vector3> v, List<int> t, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
    {
        if (Vector3.Dot(Vector3.Cross(b - a, c - a), normal) < 0f) (b, d) = (d, b);
        int k = v.Count;
        v.Add(a); v.Add(b); v.Add(c); v.Add(d);
        t.Add(k); t.Add(k + 1); t.Add(k + 2);
        t.Add(k); t.Add(k + 2); t.Add(k + 3);
    }

    void MakeMeshObject(string name, List<Vector3> v, List<int> t, Material mat, bool withCollider)
    {
        var mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        mesh.SetVertices(v);
        mesh.SetTriangles(t, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        if (withCollider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
        generated.Add(go);
    }
}
