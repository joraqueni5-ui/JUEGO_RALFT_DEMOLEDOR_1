using UnityEngine;
using UnityEngine.UI;
using DemoledorUnifranz.UI.Menus;

/// <summary>
/// El logotipo del menú de inicio con la temporada: nieve sobre las letras y un gorro de Papá Noel en la "R" (Navidad),
/// o baba verde que chorrea y un sombrero de bruja (Halloween), con el lema "¡EDICIÓN NAVIDEÑA!" / "¡EDICIÓN HALLOWEEN!"
/// latiendo debajo. Lo agrega TemaSerio al convertir el cartel en logotipo. Se actualiza si cambia la temporada.
/// </summary>
public class LogoTemporada : MonoBehaviour
{
    private Image logo, encima, gorro;
    private Text lema;

    public static void Poner(Image logo)
    {
        if (logo == null) return;
        LogoTemporada l = logo.GetComponent<LogoTemporada>();
        if (l == null) l = logo.gameObject.AddComponent<LogoTemporada>();
        l.logo = logo;
        l.Construir();
    }

    private void OnEnable() { Temporada.Cambio += Construir; }
    private void OnDisable() { Temporada.Cambio -= Construir; }

    private void Construir()
    {
        if (logo == null) return;
        bool activa = Temporada.Activa;

        if (encima == null)
        {
            encima = Hijo("LogoTemporadaEncima");
            RectTransform rt = encima.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
        encima.sprite = Temporada.Arte("logo_encima");
        encima.enabled = activa && encima.sprite != null;

        if (gorro == null) gorro = Hijo("LogoTemporadaGorro");
        gorro.sprite = Temporada.Arte("gorro");
        gorro.enabled = activa && gorro.sprite != null;

        if (lema == null)
        {
            lema = FabricaUIArcade.CrearTexto(transform, "LogoTemporadaLema", "", 34, Color.white, TextAnchor.MiddleCenter, 3f, 3f);
            RectTransform rt = lema.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.sizeDelta = new Vector2(900f, 50f);
            rt.anchoredPosition = new Vector2(0f, -6f);
        }
        lema.text = Temporada.Edicion;
        lema.color = Temporada.EsNavidad ? new Color(1f, 0.86f, 0.3f) : new Color(1f, 0.55f, 0.15f);
        lema.enabled = activa;
    }

    private Image Hijo(string nombre)
    {
        GameObject g = new GameObject(nombre, typeof(RectTransform), typeof(Image));
        g.transform.SetParent(transform, false);
        Image img = g.GetComponent<Image>();
        img.raycastTarget = false;
        img.preserveAspect = true;
        return img;
    }

    private void LateUpdate()
    {
        if (logo == null || logo.sprite == null) return;
        // Zona real donde se dibuja el logo (conserva su proporción dentro de su rectángulo).
        RectTransform rt = logo.rectTransform;
        Rect r = rt.rect;
        float aspecto = logo.sprite.rect.width / Mathf.Max(1f, logo.sprite.rect.height);
        float w = r.width, h = r.height;
        if (w / Mathf.Max(1f, h) > aspecto) w = h * aspecto; else h = w / aspecto;

        if (gorro != null && gorro.enabled)
        {
            // Sobre la "R", inclinado.
            RectTransform g = gorro.rectTransform;
            g.anchorMin = g.anchorMax = new Vector2(0.5f, 0.5f);
            g.pivot = new Vector2(0.5f, 0f);
            float ancho = w * 0.11f;
            g.sizeDelta = new Vector2(ancho, ancho * 0.8f);
            g.anchoredPosition = new Vector2(-w * 0.5f + w * 0.05f, h * 0.5f - h * 0.2f);   // relativo al centro del logo
            g.localRotation = Quaternion.Euler(0f, 0f, 14f);
        }
        if (lema != null && lema.enabled)
        {
            float e = 1f + 0.05f * Mathf.Sin(Time.unscaledTime * 3.2f);
            lema.rectTransform.localScale = new Vector3(e, e, 1f);
        }
    }
}
