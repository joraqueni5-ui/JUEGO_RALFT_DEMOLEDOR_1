using UnityEngine;

/// <summary>
/// Gorro de la temporada sobre la cabeza de un personaje: gorro de Papá Noel en Navidad, sombrero de bruja en Halloween
/// (los villanos llevan su propia versión: gorro grande o cuernos). Sigue al sprite del cuerpo como los accesorios de
/// PREMIOS: se escala con él, se voltea, se oculta y parpadea con él. Si cambia la temporada en las opciones, se
/// actualiza solo; fuera de temporada no se ve.
/// </summary>
public class GorroTemporada : MonoBehaviour
{
    /// <summary>Alto de los cuadros de los personajes (78 px a 100 px por unidad), como en AccesorioJugador.</summary>
    private const float AlturaPersonaje = 0.78f;

    private SpriteRenderer cuerpo, gorro;
    private bool villano;
    private float hundir = 0.14f, escala = 1f;

    /// <summary>Pone (o actualiza) el gorro. 'cuerpo' es el sprite del personaje.</summary>
    public static GorroTemporada Poner(GameObject quien, SpriteRenderer cuerpo, bool villano = false, float hundir = 0.14f, float escala = 1f)
    {
        if (quien == null || cuerpo == null) return null;
        GorroTemporada g = quien.GetComponent<GorroTemporada>();
        if (g == null) g = quien.AddComponent<GorroTemporada>();
        g.cuerpo = cuerpo;
        g.villano = villano;
        g.hundir = hundir;
        g.escala = escala;
        g.Construir();
        return g;
    }

    private void OnEnable() { Temporada.Cambio += Construir; }
    private void OnDisable() { Temporada.Cambio -= Construir; }

    private void OnDestroy()
    {
        if (gorro != null) Destroy(gorro.gameObject);
    }

    private void Construir()
    {
        if (cuerpo == null) return;
        Sprite s = Temporada.Arte(villano ? "gorro_villano" : "gorro");
        if (s == null)
        {
            if (gorro != null) gorro.enabled = false;
            return;
        }
        if (gorro == null)
        {
            GameObject g = new GameObject("GorroTemporada");
            g.transform.SetParent(cuerpo.transform, false);
            gorro = g.AddComponent<SpriteRenderer>();
            gorro.spriteSortPoint = SpriteSortPoint.Pivot;
        }
        gorro.sprite = s;
    }

    private void LateUpdate()
    {
        if (gorro == null || cuerpo == null) return;
        Sprite s = cuerpo.sprite;
        bool ver = Temporada.Activa && gorro.sprite != null && cuerpo.enabled && s != null && cuerpo.gameObject.activeInHierarchy;
        if (gorro.enabled != ver) gorro.enabled = ver;
        if (!ver) return;
        Bounds b = s.bounds;
        float e = b.size.y / AlturaPersonaje * escala;
        gorro.transform.localScale = new Vector3(e, e, 1f);
        gorro.transform.localPosition = new Vector3(b.center.x, b.max.y - hundir * b.size.y, 0f);
        gorro.transform.localRotation = Quaternion.identity;
        gorro.flipX = cuerpo.flipX;
        gorro.sortingLayerID = cuerpo.sortingLayerID;
        gorro.sortingOrder = cuerpo.sortingOrder + 1;
        gorro.color = cuerpo.color;
    }
}
