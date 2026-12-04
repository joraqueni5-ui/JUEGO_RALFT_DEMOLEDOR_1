using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Sombra ovalada en el piso bajo un personaje. Se queda en el suelo cuando el personaje sube (salto, brinco, lanzado
/// por el aire): se achica y se aclara cuanto más alto está, así en la vista desde arriba se entiende que está saltando.
/// Es un objeto aparte (no un hijo) para no cambiar la jerarquía del personaje; se borra sola si el personaje desaparece.
/// </summary>
public class SombraPies : MonoBehaviour
{
    private Transform objetivo;
    private SpriteRenderer dibujo, sr;
    private System.Func<float> elevacion;
    private Vector2 desplazamiento;
    private float ancho, alfa;
    private bool soloEnElAire;

    /// <param name="objetivo">Personaje a seguir.</param>
    /// <param name="dibujo">Su sprite: la sombra se oculta y se desvanece con él.</param>
    /// <param name="elevacion">Altura actual sobre el piso (baldosas).</param>
    /// <param name="desplazamiento">Dónde están los pies respecto del origen del personaje.</param>
    /// <param name="ancho">Ancho de la sombra en el piso (baldosas).</param>
    /// <param name="soloEnElAire">True: solo se ve mientras está en el aire.</param>
    public static SombraPies Crear(Transform objetivo, SpriteRenderer dibujo, System.Func<float> elevacion, Vector2 desplazamiento,
        float ancho, float alfa = 0.3f, bool soloEnElAire = false)
    {
        if (objetivo == null) return null;
        GameObject g = new GameObject("SombraPies_" + objetivo.name);
        if (objetivo.gameObject.scene.IsValid()) SceneManager.MoveGameObjectToScene(g, objetivo.gameObject.scene);
        SombraPies s = g.AddComponent<SombraPies>();
        s.sr = g.AddComponent<SpriteRenderer>();
        s.sr.sprite = Provisional.Circulo;
        s.sr.color = new Color(0f, 0f, 0f, 0f);
        s.sr.spriteSortPoint = SpriteSortPoint.Pivot;
        s.sr.enabled = false;
        s.objetivo = objetivo;
        s.dibujo = dibujo;
        s.elevacion = elevacion;
        s.desplazamiento = desplazamiento;
        s.ancho = ancho;
        s.alfa = alfa;
        s.soloEnElAire = soloEnElAire;
        return s;
    }

    private void LateUpdate()
    {
        if (objetivo == null) { Destroy(gameObject); return; }
        float h = 0f;
        if (elevacion != null) { try { h = Mathf.Max(0f, elevacion()); } catch { h = 0f; } }
        bool ver = objetivo.gameObject.activeInHierarchy && dibujo != null && dibujo.enabled && (!soloEnElAire || h > 0.05f);
        float a = ver ? alfa * dibujo.color.a * Mathf.Clamp(1.15f - h * 0.2f, 0.35f, 1f) : 0f;
        bool visible = a > 0.01f;
        if (sr.enabled != visible) sr.enabled = visible;
        if (!visible) return;

        float e = 1f / (1f + h * 0.28f);
        Vector3 p = objetivo.position + (Vector3)desplazamiento;
        transform.position = p;
        transform.localScale = new Vector3(ancho * e, ancho * 0.38f * e, 1f);
        sr.color = new Color(0f, 0f, 0f, a);
        sr.sortingOrder = Provisional.OrdenY(p.y) - 3;
    }
}
