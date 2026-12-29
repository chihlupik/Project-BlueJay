using UnityEngine;

[ExecuteAlways]
[RequireComponent(typeof(MeshRenderer))]
public class CharacterFaceController : MonoBehaviour
{
    [Header("Настройки атласа (3 столбца x 6 рядов)")]
    public int columns = 3;
    public int rows = 6;

    [Header("Дебаг-просмотр в редакторе и в игре")]
    [Tooltip("Передвигайте ползунок, чтобы проверить каждое из 18 лиц (0 - первое, 17 - последнее)")]
    [Range(0, 17)]
    public int debugFaceIndex = 0;

    [Tooltip("Включить переключение лиц клавишами [ и ] во время игры")]
    public bool enableKeyboardDebug = true;

    private MeshRenderer meshRenderer;
    private Material runtimeMat;
    private int lastAppliedIndex = -1;

    // Удобные имена для вызова из кода диалогов (по порядку слева направо, сверху вниз)
    public enum FaceEmotion
    {
        SmugCat = 0,        // 1-й ряд, лево: хитрый кот
        HappySquint = 1,    // 1-й ряд, центр: радость > <
        ShySmile = 2,       // 1-й ряд, право: стеснительная улыбка
        Surprised = 3,      // 2-й ряд, лево: удивление O O
        Wink = 4,           // 2-й ряд, центр: подмигивание > o
        CryingCat = 5,      // 2-й ряд, право: плач TT w TT
        Shocked = 6,        // 3-й ряд, лево: шок (o) (o)
        ExcitedCat = 7,     // 3-й ряд, центр: восторг > w <
        Dizzy = 8,          // 3-й ряд, право: головокружение @ ~ @
        Angry = 9,          // 4-й ряд, лево: злость
        CalmCat = 10,       // 4-й ряд, центр: спокойный кот o w o
        Thinking = 11,      // 4-й ряд, право: задумчивость / пузырь
        ScribbleHappy = 12, // 5-й ряд, лево: зачеркнутые глаза + улыбка
        DizzyDrool = 13,    // 5-й ряд, центр: спирали + слюнка
        ScribbleDrool = 14, // 5-й ряд, право: зачеркнутые глаза + слюнка
        BlushCat = 15,      // 6-й ряд, лево: румяный кот
        DerpTongue = 16,    // 6-й ряд, центр: язык набок
        TinyDots = 17       // 6-й ряд, право: маленькие точки
    }

    void OnEnable()
    {
        InitMaterial();
        SetFace(debugFaceIndex, true);
    }

    void InitMaterial()
    {
        if (meshRenderer == null)
            meshRenderer = GetComponent<MeshRenderer>();

        if (meshRenderer == null) return;

        // В редакторе используем sharedMaterial (чтобы не плодить утечки), в игре — личный экземпляр material
        if (Application.isPlaying)
            runtimeMat = meshRenderer.material;
        else
            runtimeMat = meshRenderer.sharedMaterial;
    }

    void Update()
    {
        // Обновляем лицо при изменении ползунка в Inspector
        if (debugFaceIndex != lastAppliedIndex)
        {
            SetFace(debugFaceIndex, true);
        }

        // Быстрое переключение в режиме Play клавишами [ и ]
        if (Application.isPlaying && enableKeyboardDebug)
        {
            if (Input.GetKeyDown(KeyCode.RightBracket))
            {
                debugFaceIndex = (debugFaceIndex + 1) % (columns * rows);
                SetFace(debugFaceIndex);
            }
            else if (Input.GetKeyDown(KeyCode.LeftBracket))
            {
                debugFaceIndex = (debugFaceIndex - 1 + (columns * rows)) % (columns * rows);
                SetFace(debugFaceIndex);
            }
        }
    }

    // Вызов по номеру от 0 до 17
    public void SetFace(int index, bool force = false)
    {
        if (runtimeMat == null) InitMaterial();
        if (runtimeMat == null) return;

        int totalFaces = columns * rows;
        index = Mathf.Clamp(index, 0, totalFaces - 1);

        if (!force && index == lastAppliedIndex) return;

        debugFaceIndex = index;
        lastAppliedIndex = index;

        int col = index % columns;
        int row = index / columns;

        float scaleX = 1f / columns;
        float scaleY = 1f / rows;

        // В Unity UV-координата Y идет снизу вверх, поэтому переворачиваем номер ряда
        float offsetX = col * scaleX;
        float offsetY = 1f - ((row + 1) * scaleY);

        // В URP Unlit основная текстура называется "_BaseMap"
        if (runtimeMat.HasProperty("_BaseMap"))
        {
            runtimeMat.SetTextureScale("_BaseMap", new Vector2(scaleX, scaleY));
            runtimeMat.SetTextureOffset("_BaseMap", new Vector2(offsetX, offsetY));
        }
        else
        {
            runtimeMat.mainTextureScale = new Vector2(scaleX, scaleY);
            runtimeMat.mainTextureOffset = new Vector2(offsetX, offsetY);
        }
    }

    // Удобный вызов из скриптов диалога по названию эмоции
    public void SetEmotion(FaceEmotion emotion)
    {
        SetFace((int)emotion);
    }

    // Кнопки быстрого теста в контекстном меню компонента (три точки справа от скрипта в Inspector)
    [ContextMenu("Дебаг: Следующее лицо")]
    public void NextFaceDebug()
    {
        SetFace((debugFaceIndex + 1) % (columns * rows), true);
    }

    [ContextMenu("Дебаг: Предыдущее лицо")]
    public void PrevFaceDebug()
    {
        SetFace((debugFaceIndex - 1 + (columns * rows)) % (columns * rows), true);
    }
}

