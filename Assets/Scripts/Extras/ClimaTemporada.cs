using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using DemoledorUnifranz.Game;
using DemoledorUnifranz.UI.Menus;

/// <summary>
/// El clima de la temporada sobre la pantalla, en TODAS las escenas (menú, historia, pisos, fachada y final):
///   Navidad    nieve que cae meciéndose; en el menú y la pantalla final, una guirnalda de luces arriba.
///   Halloween  hojas secas, murciélagos que cruzan la pantalla y una viñeta morada; telarañas en las esquinas del menú.
/// En la pantalla final aparece el saludo ("¡FELIZ NAVIDAD...!"). Es un lienzo propio que no recibe toques (no tapa
/// botones) y queda debajo de los controles táctiles. Fuera de temporada no dibuja nada.
/// </summary>
public class ClimaTemporada : MonoBehaviour
{
    private static ClimaTemporada inst;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Iniciar()
    {
        if (inst != null) return;
        GameObject g = new GameObject("[ClimaTemporada]");
        DontDestroyOnLoad(g);
        inst = g.AddComponent<ClimaTemporada>();
    }

    private class Particula
    {
        public RectTransform rt;
        public Image img;
        public Vector2 vel;
        public float fase, giro;
    }

    private class Murcielago
    {
        public RectTransform rt;
        public Image img;
        public Vector2 vel;
        public float fase;
    }

    private Canvas canvas;
    private RectTransform raiz;
    private readonly List<Particula> particulas = new List<Particula>();
    private readonly List<Murcielago> murcielagos = new List<Murcielago>();
    private readonly List<Image> luces = new List<Image>();
    private Sprite[] cuadrosLuces, cuadrosMurcielago;
    private Text saludo;
    private float proximaBandada;

    private void Awake()
    {
        canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 105;   // encima del juego y del HUD, debajo de los controles táctiles (110)
        CanvasScaler cs = gameObject.AddComponent<CanvasScaler>();
        cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        cs.referenceResolution = new Vector2(1920f, 1080f);
        cs.matchWidthOrHeight = 0.5f;
        raiz = (RectTransform)transform;
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += AlCargar;
        Temporada.Cambio += Reconstruir;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= AlCargar;
        Temporada.Cambio -= Reconstruir;
    }

    private void Start() { Reconstruir(); }

    private void AlCargar(Scene escena, LoadSceneMode modo)
    {
        if (modo == LoadSceneMode.Single) Reconstruir();
    }

    private static bool EsPantallaDeMenu
    {
        get
        {
            string n = SceneManager.GetActiveScene().name;
            return n == Escenas.MenuPrincipal || n == Escenas.FinJuego;
        }
    }

    // ------------------------------------------------------------ construcción
    private void Reconstruir()
    {
        for (int i = transform.childCount - 1; i >= 0; i--) Destroy(transform.GetChild(i).gameObject);
        particulas.Clear();
        murcielagos.Clear();
        luces.Clear();
        saludo = null;
        // Los cuadros dependen de la temporada: si no se borran, al pasar de Halloween a Navidad seguían saliendo murciélagos.
        cuadrosMurcielago = null;
        cuadrosLuces = null;

        bool activa = Temporada.Activa;
        canvas.enabled = activa;
        if (!activa) return;

        bool menu = EsPantallaDeMenu;
        bool movil = Application.isMobilePlatform;
        Sprite[] parts = Temporada.Particulas;

        if (Temporada.EsHalloween)
        {
            Image v = Imagen("Vineta", Temporada.Arte("vineta"), new Color(1f, 1f, 1f, menu ? 0.75f : 0.45f));
            v.preserveAspect = false;
            Estirar(v.rectTransform);
            cuadrosMurcielago = Temporada.Serie("murcielago_", 3);
            proximaBandada = Time.unscaledTime + Random.Range(2f, 5f);
        }

        // Nieve u hojas (menos en los pisos y en el celular: no deben distraer ni pesar).
        if (parts != null)
        {
            int cantidad = Temporada.EsNavidad ? (menu ? 48 : 26) : (menu ? 16 : 9);
            if (movil) cantidad = Mathf.CeilToInt(cantidad * 0.7f);
            for (int i = 0; i < cantidad; i++)
            {
                Sprite s = parts[i % parts.Length];
                Particula p = new Particula();
                p.img = Imagen("Particula", s, Color.white);
                p.rt = p.img.rectTransform;
                float tam = Temporada.EsNavidad ? Random.Range(10f, 22f) : Random.Range(20f, 30f);
                p.rt.sizeDelta = new Vector2(tam, tam);
                p.vel = Temporada.EsNavidad ? new Vector2(Random.Range(-15f, 15f), -Random.Range(45f, 95f))
                                            : new Vector2(Random.Range(10f, 45f), -Random.Range(55f, 90f));
                p.fase = Random.Range(0f, 10f);
                p.giro = Temporada.EsNavidad ? 0f : Random.Range(-90f, 90f);
                p.img.color = new Color(1f, 1f, 1f, Temporada.EsNavidad ? Random.Range(0.55f, 0.95f) : 0.9f);
                Reubicar(p, true);
                particulas.Add(p);
            }
        }

        if (menu)
        {
            // Guirnalda de luces de lado a lado, arriba.
            cuadrosLuces = Temporada.Serie("guirnalda_", 2);
            if (cuadrosLuces != null)
            {
                float ancho = 96f, alto = 30f;
                for (int i = 0; i < 30; i++)
                {
                    Image img = Imagen("Guirnalda", cuadrosLuces[i % 2], Color.white);
                    RectTransform rt = img.rectTransform;
                    rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
                    rt.pivot = new Vector2(0f, 1f);
                    rt.sizeDelta = new Vector2(ancho, alto);
                    rt.anchoredPosition = new Vector2(i * ancho, -2f);
                    luces.Add(img);
                }
            }
            // Telarañas en las esquinas de arriba (Halloween).
            if (Temporada.EsHalloween)
            {
                Sprite tela = Temporada.Arte("telarana");
                for (int lado = 0; lado < 2 && tela != null; lado++)
                {
                    Image img = Imagen("Telarana", tela, new Color(1f, 1f, 1f, 0.85f));
                    RectTransform rt = img.rectTransform;
                    rt.anchorMin = rt.anchorMax = new Vector2(lado, 1f);
                    rt.pivot = new Vector2(lado, 1f);
                    rt.sizeDelta = new Vector2(190f, 190f);
                    rt.anchoredPosition = Vector2.zero;
                    rt.localScale = new Vector3(lado == 0 ? 1f : -1f, 1f, 1f);
                }
            }
            // Saludo en la pantalla final.
            if (SceneManager.GetActiveScene().name == Escenas.FinJuego && !string.IsNullOrEmpty(Temporada.Saludo))
            {
                saludo = FabricaUIArcade.CrearTexto(transform, "Saludo", Temporada.Saludo, 46,
                    Temporada.EsNavidad ? new Color(1f, 0.86f, 0.3f) : new Color(1f, 0.55f, 0.15f), TextAnchor.MiddleCenter, 4f, 4f);
                RectTransform rt = saludo.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
                rt.pivot = new Vector2(0.5f, 1f);
                rt.sizeDelta = new Vector2(1700f, 70f);
                rt.anchoredPosition = new Vector2(0f, -40f);
            }
        }
    }

    private Image Imagen(string nombre, Sprite sprite, Color color)
    {
        GameObject g = new GameObject(nombre, typeof(RectTransform), typeof(Image));
        g.transform.SetParent(transform, false);
        Image img = g.GetComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        img.preserveAspect = true;
        RectTransform rt = img.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        return img;
    }

    private static void Estirar(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    private void Reubicar(Particula p, bool enCualquierLado)
    {
        Rect r = raiz.rect;
        float y = enCualquierLado ? Random.Range(r.yMin, r.yMax) : r.yMax + 20f;
        p.rt.anchoredPosition = new Vector2(Random.Range(r.xMin - 60f, r.xMax), y);
    }

    // ------------------------------------------------------------ animación
    private void Update()
    {
        if (!canvas.enabled) return;
        float t = Time.unscaledTime;
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        Rect r = raiz.rect;

        for (int i = 0; i < particulas.Count; i++)
        {
            Particula p = particulas[i];
            Vector2 v = p.vel + new Vector2(Mathf.Sin(t * 1.3f + p.fase) * 22f, 0f);
            p.rt.anchoredPosition += v * dt;
            if (p.giro != 0f) p.rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 1.7f + p.fase) * p.giro);
            Vector2 a = p.rt.anchoredPosition;
            if (a.y < r.yMin - 30f || a.x > r.xMax + 40f) Reubicar(p, false);
        }

        if (luces.Count > 0 && cuadrosLuces != null)
        {
            int cuadro = (int)(t * 1.6f) % 2;
            for (int i = 0; i < luces.Count; i++) luces[i].sprite = cuadrosLuces[(i + cuadro) % 2];
        }

        if (saludo != null)
        {
            float e = 1f + 0.04f * Mathf.Sin(t * 3f);
            saludo.rectTransform.localScale = new Vector3(e, e, 1f);
        }

        ActualizarMurcielagos(t, dt, r);
    }

    private void ActualizarMurcielagos(float t, float dt, Rect r)
    {
        if (cuadrosMurcielago == null || !Temporada.EsHalloween) return;
        if (t >= proximaBandada && murcielagos.Count == 0)
        {
            proximaBandada = t + Random.Range(EsPantallaDeMenu ? 6f : 12f, EsPantallaDeMenu ? 11f : 22f);
            int n = Random.Range(2, 5);
            bool haciaDerecha = Random.value < 0.5f;
            float y0 = Random.Range(r.yMin + r.height * 0.35f, r.yMax - 120f);
            for (int i = 0; i < n; i++)
            {
                Murcielago m = new Murcielago();
                m.img = Imagen("Murcielago", cuadrosMurcielago[0], Color.white);
                m.rt = m.img.rectTransform;
                float tam = Random.Range(56f, 84f);
                m.rt.sizeDelta = new Vector2(tam, tam * 0.62f);
                float x = haciaDerecha ? r.xMin - 80f - i * 70f : r.xMax + 80f + i * 70f;
                m.rt.anchoredPosition = new Vector2(x, y0 + Random.Range(-70f, 70f));
                m.vel = new Vector2((haciaDerecha ? 1f : -1f) * Random.Range(320f, 430f), Random.Range(-30f, 40f));
                m.fase = Random.Range(0f, 6f);
                murcielagos.Add(m);
            }
        }
        for (int i = murcielagos.Count - 1; i >= 0; i--)
        {
            Murcielago m = murcielagos[i];
            m.rt.anchoredPosition += (m.vel + new Vector2(0f, Mathf.Sin(t * 7f + m.fase) * 60f)) * dt;
            m.img.sprite = cuadrosMurcielago[(int)(t * 12f + m.fase) % cuadrosMurcielago.Length];
            float x = m.rt.anchoredPosition.x;
            if (x < r.xMin - 400f || x > r.xMax + 400f)
            {
                Destroy(m.rt.gameObject);
                murcielagos.RemoveAt(i);
            }
        }
    }
}
