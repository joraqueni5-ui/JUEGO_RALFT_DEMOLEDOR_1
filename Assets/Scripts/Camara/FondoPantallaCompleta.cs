using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Pinta de negro, en cada cuadro, las zonas de la pantalla que la cámara del juego no dibuja (la franja del HUD y, en
/// celulares anchos, las bandas laterales de los controles). En Android nadie borraba esas zonas y quedaban "fantasmas"
/// de la palanca.
///
/// Antes era una segunda cámara que limpiaba toda la pantalla: costaba un pase de render completo por cuadro. Ahora son
/// cuatro rectángulos negros en un lienzo propio que se dibuja debajo de toda la interfaz: el mismo resultado por una
/// fracción del costo (el lienzo no cambia salvo que cambie el tamaño de la zona de juego).
/// </summary>
public class FondoPantallaCompleta : MonoBehaviour
{
    private Camera principal;
    private Canvas canvas;
    private Image izquierda, derecha, arriba, abajo;
    private Rect ultimo = new Rect(-1f, -1f, -1f, -1f);

    /// <summary>Crea (una sola vez) las bandas negras para 'principal'.</summary>
    public static void Asegurar(Camera principal, Color color)
    {
        if (principal == null) return;
        FondoPantallaCompleta f = principal.GetComponent<FondoPantallaCompleta>();
        if (f == null) f = principal.gameObject.AddComponent<FondoPantallaCompleta>();
        f.principal = principal;
        f.Crear(color);
    }

    private void Crear(Color color)
    {
        if (canvas != null) return;
        GameObject g = new GameObject("FondoPantallaCompleta", typeof(RectTransform), typeof(Canvas));
        g.transform.SetParent(transform, false);
        canvas = g.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = -1000;   // debajo de toda la interfaz (HUD, controles, menús)
        Color c = new Color(color.r, color.g, color.b, 1f);
        izquierda = Banda("Izquierda", c);
        derecha = Banda("Derecha", c);
        arriba = Banda("Arriba", c);
        abajo = Banda("Abajo", c);
        Actualizar();
    }

    private Image Banda(string nombre, Color color)
    {
        GameObject g = new GameObject(nombre, typeof(RectTransform), typeof(Image));
        g.transform.SetParent(canvas.transform, false);
        Image img = g.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        RectTransform rt = img.rectTransform;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        return img;
    }

    private static void Zona(Image img, float x0, float y0, float x1, float y1)
    {
        bool ver = x1 - x0 > 0.0001f && y1 - y0 > 0.0001f;
        if (img.enabled != ver) img.enabled = ver;
        if (!ver) return;
        RectTransform rt = img.rectTransform;
        rt.anchorMin = new Vector2(x0, y0);
        rt.anchorMax = new Vector2(x1, y1);
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    private void LateUpdate() { Actualizar(); }

    private void Actualizar()
    {
        if (canvas == null) return;
        if (principal == null) { if (canvas.enabled) canvas.enabled = false; return; }
        Rect r = principal.rect;
        if (r == ultimo) return;   // solo se toca el lienzo si cambia la zona de juego
        ultimo = r;
        float x0 = Mathf.Clamp01(r.xMin), x1 = Mathf.Clamp01(r.xMax), y0 = Mathf.Clamp01(r.yMin), y1 = Mathf.Clamp01(r.yMax);
        bool parcial = x0 > 0.0001f || y0 > 0.0001f || x1 < 0.9999f || y1 < 0.9999f;
        canvas.enabled = parcial;
        if (!parcial) return;
        Zona(izquierda, 0f, 0f, x0, 1f);
        Zona(derecha, x1, 0f, 1f, 1f);
        Zona(arriba, x0, y1, x1, 1f);
        Zona(abajo, x0, 0f, x1, y0);
    }
}
