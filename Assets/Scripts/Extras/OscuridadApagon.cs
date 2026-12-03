using UnityEngine;

/// <summary>
/// Apagón de verdad: cuando se va la luz, todo el piso queda a oscuras y solo se ve un círculo alrededor de tu personaje
/// (como una linterna), con borde suave. Fuera de ese círculo no se ven ni los objetos, ni los potenciadores, ni los
/// villanos: de ellos solo brillan los ojos (DemoledorCenital y MiniVillano los dibujan encima de la oscuridad).
/// Sigue a IluminacionNivel.Apagon (que también parpadea antes del corte). La agrega PeligrosPiso en los pisos con
/// apagones. Es hija de la cámara, así en multijugador cada equipo dibuja su propia oscuridad alrededor de su personaje.
/// </summary>
[DefaultExecutionOrder(1000)]
public class OscuridadApagon : MonoBehaviour
{
    /// <summary>Orden de dibujo de la oscuridad: encima de todo el mundo del juego (los ojos van en OrdenOjos).</summary>
    public const int Orden = 5000;
    public const int OrdenOjos = 5001;

    [Tooltip("Radio (baldosas) en el que se ve todo claro alrededor del personaje.")]
    public float radioClaro = 1.7f;
    [Tooltip("Radio (baldosas) donde termina el borde suave.")]
    public float radioBorde = 3.1f;
    [Range(0.5f, 1f)] public float oscuridadMaxima = 0.97f;

    private Transform raiz;
    private SpriteRenderer circulo;
    private SpriteRenderer[] bandas = new SpriteRenderer[4];
    private static Sprite spriteCirculo, spriteLleno;
    private float mitad;

    private void Start()
    {
        Camera cam = Camera.main;
        raiz = new GameObject("OscuridadApagon").transform;
        if (cam != null) raiz.SetParent(cam.transform, false);   // hija de la cámara: no viaja por la red
        CrearSprites();
        circulo = Crear("Linterna", spriteCirculo);
        for (int i = 0; i < 4; i++) bandas[i] = Crear("Banda" + i, spriteLleno);
        mitad = radioBorde + 0.2f;
        circulo.transform.localScale = Vector3.one;   // el sprite ya mide 2 * mitad unidades
        // Bandas negras alrededor del círculo, grandes para cubrir la pantalla aunque se vea el mapa completo.
        float lejos = 120f;
        bandas[0].transform.localPosition = new Vector3(-mitad - lejos * 0.5f, 0f, 0f);
        bandas[0].transform.localScale = new Vector3(lejos, lejos * 2f, 1f);
        bandas[1].transform.localPosition = new Vector3(mitad + lejos * 0.5f, 0f, 0f);
        bandas[1].transform.localScale = new Vector3(lejos, lejos * 2f, 1f);
        bandas[2].transform.localPosition = new Vector3(0f, mitad + lejos * 0.5f, 0f);
        bandas[2].transform.localScale = new Vector3(mitad * 2f, lejos, 1f);
        bandas[3].transform.localPosition = new Vector3(0f, -mitad - lejos * 0.5f, 0f);
        bandas[3].transform.localScale = new Vector3(mitad * 2f, lejos, 1f);
        Aplicar(0f);
    }

    private SpriteRenderer Crear(string nombre, Sprite sprite)
    {
        GameObject g = new GameObject(nombre);
        g.transform.SetParent(raiz, false);
        SpriteRenderer sr = g.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = Orden;
        sr.color = new Color(0f, 0f, 0f, 0f);
        return sr;
    }

    /// <summary>Círculo con el centro transparente y el borde que se oscurece suave (generado una vez).</summary>
    private void CrearSprites()
    {
        if (spriteLleno == null)
        {
            Texture2D t = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            Color32[] px = new Color32[16];
            for (int i = 0; i < 16; i++) px[i] = new Color32(255, 255, 255, 255);
            t.SetPixels32(px);
            t.Apply();
            spriteLleno = Sprite.Create(t, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
        }
        if (spriteCirculo == null)
        {
            const int n = 128;
            float mitadU = radioBorde + 0.2f;
            Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false);
            t.wrapMode = TextureWrapMode.Clamp;
            t.filterMode = FilterMode.Bilinear;
            Color32[] px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy) * mitadU;   // en baldosas
                    float k = Mathf.Clamp01((r - radioClaro) / Mathf.Max(0.01f, radioBorde - radioClaro));
                    k = k * k * (3f - 2f * k);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(k * 255f));
                }
            t.SetPixels32(px);
            t.Apply();
            spriteCirculo = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n / (mitadU * 2f));
        }
    }

    private void LateUpdate()
    {
        if (raiz == null) return;
        float a = IluminacionNivel.Apagon * oscuridadMaxima;
        Vector2 propia;
        if (!CamaraPisoCenital.PosicionPropia(out propia)) a = 0f;
        else raiz.position = new Vector3(propia.x, propia.y + 0.35f, 0f);
        Aplicar(a);
    }

    private void Aplicar(float a)
    {
        bool ver = a > 0.003f;
        if (circulo == null) return;
        if (circulo.enabled != ver) { circulo.enabled = ver; foreach (SpriteRenderer b in bandas) if (b != null) b.enabled = ver; }
        if (!ver) return;
        Color c = new Color(0f, 0f, 0f, a);
        circulo.color = c;
        foreach (SpriteRenderer b in bandas) if (b != null) b.color = c;
    }

    private void OnDestroy()
    {
        if (raiz != null) Destroy(raiz.gameObject);
    }
}
