using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// El aviso GRANDE y animado de la furia, el mismo de los pisos: "¡DESATA TU FURIA!" con las teclas [K] + [L] que se
/// hunden al ritmo (en el celular, el rayo del botón FURIA y "¡TOCA EL BOTÓN DEL RAYO!"). Se puede tocar para activar.
/// Lo usa el nivel final (FuriaFachada) para que se vea igual que en el resto del juego.
/// </summary>
public class AvisoFuria
{
    private RectTransform grupo, teclaK, teclaL;
    private Image brillo, caraK, caraL, iconoFuria;
    private Text titulo, sub, letraK, letraL, mas;
    private Sprite spTecla, spTeclaPresionada;
    private float inicio = -1f;
    private Color color;

    public static AvisoFuria Crear(Transform lienzo, Font fuente, Color color, UnityAction alTocar)
    {
        AvisoFuria a = new AvisoFuria();
        a.color = color;
        a.spTecla = ArteExtra.Uno("Ira/tecla");
        a.spTeclaPresionada = ArteExtra.Uno("Ira/tecla_presionada");

        Image raiz = NuevaImagen("AvisoFuria", lienzo, null, new Color(0f, 0f, 0f, 0f));
        a.grupo = raiz.rectTransform;
        a.grupo.anchorMin = a.grupo.anchorMax = new Vector2(0.5f, 0.6f);
        a.grupo.sizeDelta = new Vector2(900f, 470f);
        raiz.raycastTarget = true;
        Button b = raiz.gameObject.AddComponent<Button>();
        b.transition = Selectable.Transition.None;
        if (alTocar != null) b.onClick.AddListener(alTocar);

        a.brillo = NuevaImagen("Brillo", a.grupo, ArteExtra.Uno("Ira/brillo_suave"), color);
        a.brillo.rectTransform.sizeDelta = new Vector2(980f, 560f);

        a.titulo = NuevoTexto("Titulo", a.grupo, fuente, 72, color);
        a.titulo.rectTransform.anchoredPosition = new Vector2(0f, 165f);
        a.titulo.text = "¡DESATA TU FURIA!";
        a.titulo.GetComponent<Outline>().effectDistance = new Vector2(5f, -5f);

        a.teclaK = a.CrearTecla("K", new Vector2(-165f, -5f), fuente, out a.caraK, out a.letraK);
        a.teclaL = a.CrearTecla("L", new Vector2(165f, -5f), fuente, out a.caraL, out a.letraL);

        a.mas = NuevoTexto("Mas", a.grupo, fuente, 110, Color.white);
        a.mas.text = "+";
        a.mas.GetComponent<Outline>().effectDistance = new Vector2(5f, -5f);

        a.sub = NuevoTexto("Sub", a.grupo, fuente, 44, Color.white);
        a.sub.rectTransform.anchoredPosition = new Vector2(0f, -170f);
        a.sub.text = "¡APRIÉTALAS JUNTAS!";

        // En el celular no hay teclado: en vez de K + L se muestra el rayo del botón FURIA.
        if (ControlesTactiles.DebeMostrarse)
        {
            a.teclaK.gameObject.SetActive(false);
            a.teclaL.gameObject.SetActive(false);
            a.mas.gameObject.SetActive(false);
            Sprite rayoBoton = ArteExtra.Uno("Controles/icono_furia");
            if (rayoBoton != null)
            {
                a.iconoFuria = NuevaImagen("Rayo", a.grupo, rayoBoton, Color.white);
                a.iconoFuria.rectTransform.sizeDelta = new Vector2(230f, 230f);
                a.iconoFuria.preserveAspect = true;
            }
            a.sub.text = "¡TOCA EL BOTÓN DEL RAYO!";
        }
        a.grupo.gameObject.SetActive(false);
        return a;
    }

    private RectTransform CrearTecla(string letra, Vector2 pos, Font fuente, out Image cara, out Text texto)
    {
        cara = NuevaImagen("Tecla" + letra, grupo, spTecla, Color.white);
        RectTransform rt = cara.rectTransform;
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(180f, 195f);
        if (spTecla == null) cara.color = new Color(0.92f, 0.93f, 0.97f);
        texto = NuevoTexto("Letra", rt, fuente, 112, new Color(0.08f, 0.09f, 0.16f));
        texto.text = letra;
        texto.GetComponent<Outline>().effectColor = new Color(1f, 1f, 1f, 0.5f);
        texto.GetComponent<Outline>().effectDistance = new Vector2(2f, -2f);
        return rt;
    }

    private void AnimarTecla(RectTransform rt, Image cara, Text letra, bool presionada, float t)
    {
        if (spTecla != null) cara.sprite = presionada ? spTeclaPresionada : spTecla;
        letra.rectTransform.anchoredPosition = new Vector2(0f, presionada ? -2f : 15f);
        float s = presionada ? 0.94f : 1f + 0.04f * Mathf.Sin(t * 6f);
        rt.localScale = new Vector3(s, s, 1f);
        letra.color = presionada ? Color.Lerp(new Color(0.08f, 0.09f, 0.16f), color * 0.6f, 0.7f) : new Color(0.08f, 0.09f, 0.16f);
        cara.color = presionada ? Color.Lerp(Color.white, color, 0.35f) : Color.white;
    }

    /// <summary>Llamar cada cuadro: muestra (con su animación) u oculta el aviso.</summary>
    public void Mostrar(bool mostrar)
    {
        if (grupo == null) return;
        if (grupo.gameObject.activeSelf != mostrar) grupo.gameObject.SetActive(mostrar);
        if (!mostrar) { inicio = -1f; return; }
        float t = Time.unscaledTime;
        if (inicio < 0f) inicio = t;
        float e = t - inicio;

        float pop = e < 0.4f ? Rebote(e / 0.4f) : 1f;
        float latido = 1f + 0.05f * Mathf.Sin(t * 7f);
        grupo.localScale = Vector3.one * pop * latido;
        grupo.anchoredPosition = new Vector2(0f, 10f * Mathf.Sin(t * 2.6f));
        grupo.localRotation = Quaternion.Euler(0f, 0f, 2f * Mathf.Sin(t * 3.1f));

        float p = 0.5f + 0.5f * Mathf.Sin(t * 8f);
        brillo.color = new Color(color.r, color.g, color.b, 0.35f + 0.3f * p);
        brillo.rectTransform.localScale = Vector3.one * (0.9f + 0.15f * p);
        titulo.color = Color.Lerp(color, Color.white, p * 0.5f);
        titulo.rectTransform.localScale = Vector3.one * (1f + 0.07f * p);
        sub.color = new Color(1f, 1f, 1f, 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(t * 4.5f)));
        mas.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 8f * Mathf.Sin(t * 5f));
        if (iconoFuria != null)
        {
            float ei = 1f + 0.12f * Mathf.Abs(Mathf.Sin(t * 6f));
            iconoFuria.rectTransform.localScale = new Vector3(ei, ei, 1f);
            iconoFuria.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 6f * Mathf.Sin(t * 4f));
            iconoFuria.color = Color.Lerp(Color.white, color, 0.35f + 0.25f * p);
        }

        bool golpe = (t * 1.6f) % 1f < 0.22f;
        Keyboard k = Keyboard.current;
        bool kReal = k != null && k[Key.K].isPressed;
        bool lReal = k != null && k[Key.L].isPressed;
        AnimarTecla(teclaK, caraK, letraK, golpe || kReal, t);
        AnimarTecla(teclaL, caraL, letraL, golpe || lReal, t + 0.5f);
    }

    private static float Rebote(float x)
    {
        const float c1 = 1.9f, c3 = c1 + 1f;
        x -= 1f;
        return 1f + c3 * x * x * x + c1 * x * x;
    }

    private static Image NuevaImagen(string nombre, Transform padre, Sprite sprite, Color c)
    {
        Image img = new GameObject(nombre, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        img.transform.SetParent(padre, false);
        img.sprite = sprite;
        img.color = c;
        img.raycastTarget = false;
        return img;
    }

    private static Text NuevoTexto(string nombre, Transform padre, Font fuente, int tam, Color c)
    {
        Text t = new GameObject(nombre, typeof(RectTransform), typeof(Text), typeof(Outline)).GetComponent<Text>();
        t.transform.SetParent(padre, false);
        t.font = fuente;
        t.fontSize = tam;
        t.color = c;
        t.alignment = TextAnchor.MiddleCenter;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        Outline o = t.GetComponent<Outline>();
        o.effectColor = new Color(0.04f, 0.05f, 0.12f);
        o.effectDistance = new Vector2(3f, -3f);
        return t;
    }
}
