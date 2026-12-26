using UnityEngine;

[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class InfiniteBlackOcean : MonoBehaviour
{
    [Header("Настройки сетки")]
    [Tooltip("Радиус океана до горизонта")]
    public float radius = 300f;
    [Tooltip("Количество сегментов по кругу (больше = круглее)")]
    [Range(16, 128)] public int angularSegments = 64;
    [Tooltip("Количество колец от центра к краю (больше = детальнее волны)")]
    [Range(10, 150)] public int radialRings = 60;

    [Header("Следование за игроком")]
    [Tooltip("Объект игрока или камеры (если пусто — возьмет Main Camera)")]
    public Transform target;
    [Tooltip("Высота уровня воды по оси Y")]
    public float waterLevel = -2f;

    void Start()
    {
        if (target == null && Camera.main != null)
            target = Camera.main.transform;

        GenerateRadialMesh();
    }

    void LateUpdate()
    {
        if (target == null) return;

        // Двигаем центр диска строго за игроком, сохраняя уровень воды
        transform.position = new Vector3(target.position.x, waterLevel, target.position.z);
    }

    void GenerateRadialMesh()
    {
        Mesh mesh = new Mesh();
        mesh.name = "RadialOceanMesh";

        int vertexCount = 1 + angularSegments * radialRings;
        Vector3[] vertices = new Vector3[vertexCount];
        int[] triangles = new int[angularSegments * 3 + (radialRings - 1) * angularSegments * 6];

        // Центральная вершина
        vertices[0] = Vector3.zero;

        int vIndex = 1;
        for (int r = 1; r <= radialRings; r++)
        {
            // Квадратичное распределение колец: у игрока полигонов много, у горизонта — меньше
            float normalizedR = (float)r / radialRings;
            float currentRadius = radius * (normalizedR * normalizedR);

            for (int a = 0; a < angularSegments; a++)
            {
                float angle = (float)a / angularSegments * Mathf.PI * 2f;
                float x = Mathf.Cos(angle) * currentRadius;
                float z = Mathf.Sin(angle) * currentRadius;
                vertices[vIndex++] = new Vector3(x, 0f, z);
            }
        }

        int tIndex = 0;

        // Центральный веер треугольников
        for (int a = 0; a < angularSegments; a++)
        {
            int nextA = (a + 1) % angularSegments;
            triangles[tIndex++] = 0;
            triangles[tIndex++] = 1 + nextA;
            triangles[tIndex++] = 1 + a;
        }

        // Остальные кольца
        for (int r = 1; r < radialRings; r++)
        {
            int ringStart = 1 + (r - 1) * angularSegments;
            int nextRingStart = 1 + r * angularSegments;

            for (int a = 0; a < angularSegments; a++)
            {
                int nextA = (a + 1) % angularSegments;

                int v0 = ringStart + a;
                int v1 = ringStart + nextA;
                int v2 = nextRingStart + a;
                int v3 = nextRingStart + nextA;

                triangles[tIndex++] = v0;
                triangles[tIndex++] = v1;
                triangles[tIndex++] = v2;

                triangles[tIndex++] = v1;
                triangles[tIndex++] = v3;
                triangles[tIndex++] = v2;
            }
        }

        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        GetComponent<MeshFilter>().mesh = mesh;
    }
}

