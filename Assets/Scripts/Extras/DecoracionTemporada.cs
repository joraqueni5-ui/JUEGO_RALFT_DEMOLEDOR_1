using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Cada piso decorado para la temporada:
///   Navidad    guirnaldas de luces en las paredes, coronas y calcetines colgados; árboles, regalos y muñecos de nieve
///              en los rincones, con un brillo de color junto a los árboles.
///   Halloween  guirnaldas naranjas y moradas, telarañas; calabazas con la cara encendida, velas, calderos, lápidas y
///              fantasmitas flotando en los rincones, con luz naranja junto a las calabazas.
/// Los adornos no tienen colisión (no estorban), van en los rincones (lejos del ascensor, del ventanal y de donde
/// aparece el jugador) y el reparto es siempre el mismo en cada piso: en multijugador cada equipo lo arma igual.
/// InstaladorExtras lo agrega a cada piso cenital. Si cambia la temporada en las opciones, se rehace.
/// </summary>
public class DecoracionTemporada : MonoBehaviour
{
    public int maximoGuirnaldas = 60;
    public int maximoColgados = 8;
    public int maximoRincones = 7;

    private GameObject raiz;
    private readonly List<SpriteRenderer> guirnaldas = new List<SpriteRenderer>();
    private readonly List<KeyValuePair<SpriteRenderer, Sprite[]>> animados = new List<KeyValuePair<SpriteRenderer, Sprite[]>>();
    private readonly List<KeyValuePair<Transform, float>> flotantes = new List<KeyValuePair<Transform, float>>();   // fantasma y su altura base
    private readonly List<Light2D> luces = new List<Light2D>();
    private Sprite[] cuadrosGuirnalda;
    private bool listo;

    private void OnEnable() { Temporada.Cambio += Rehacer; }
    private void OnDisable() { Temporada.Cambio -= Rehacer; }

    private IEnumerator Start()
    {
        // Después de DecoracionParedes (que cuelga cuadros a los 2 cuadros): así se evita taparlos.
        for (int i = 0; i < 4; i++) yield return null;
        listo = true;
        Rehacer();
    }

    private void Rehacer()
    {
        if (!listo) return;
        if (raiz != null) Destroy(raiz);
        guirnaldas.Clear();
        animados.Clear();
        flotantes.Clear();
        luces.Clear();
        if (!Temporada.Activa) return;
        PisoCenital piso = PisoCenital.Actual;
        if (piso == null || piso.Mapa == null) return;
        MapaCenital mapa = piso.Mapa;
        int numero = piso.Definicion != null ? piso.Definicion.numero : 0;

        Random.State antes = Random.state;
        Random.InitState(9100 + numero * 17 + (int)Temporada.Actual * 3);
        raiz = new GameObject("DecoracionTemporada");
        raiz.transform.SetParent(mapa.transform, false);
        try
        {
            Construir(mapa);
        }
        finally
        {
            Random.state = antes;
        }
    }

    private void Construir(MapaCenital mapa)
    {
        bool navidad = Temporada.EsNavidad;
        List<Vector2> evitar = new List<Vector2>();
        if (mapa.spawnJugador != null) evitar.Add(mapa.spawnJugador.position);
        if (mapa.ascensor != null) evitar.Add(mapa.ascensor.transform.position);
        if (mapa.ventanal != null) evitar.Add(mapa.ventanal.transform.position);

        // Lo que ya cuelga en las paredes (cuadros, relojes...).
        List<Vector2> colgado = new List<Vector2>();
        Transform previa = mapa.transform.Find("DecoracionParedes");
        if (previa != null) foreach (Transform h in previa) colgado.Add(h.position);

        HashSet<Vector2Int> libres = new HashSet<Vector2Int>();
        foreach (Vector2 c in mapa.CentrosTransitables) libres.Add(Celda(c));

        // Celdas con pared arriba (la pared del fondo de cada sala).
        List<Vector2> conPared = new List<Vector2>();
        foreach (Vector2 c in mapa.CentrosTransitables) if (EsPared(c + Vector2.up)) conPared.Add(c);
        conPared.Sort((a, b) => a.y != b.y ? b.y.CompareTo(a.y) : a.x.CompareTo(b.x));

        // 1) Guirnaldas de luces a lo largo de las paredes (arriba de los cuadros).
        cuadrosGuirnalda = Temporada.Serie("guirnalda_", 2);
        if (cuadrosGuirnalda != null)
        {
            int puestas = 0;
            foreach (Vector2 c in conPared)
            {
                if (puestas >= maximoGuirnaldas) break;
                SpriteRenderer sr = Provisional.Crear(raiz.transform, "Guirnalda", cuadrosGuirnalda[puestas % 2], Color.white, -139);
                sr.transform.position = new Vector3(c.x, c.y + 1.36f, 0f);
                guirnaldas.Add(sr);
                puestas++;
            }
        }

        // 2) Colgados: coronas y calcetines, o telarañas.
        string[] colgables = navidad ? new[] { "corona_pared", "calcetin", "corona_pared" } : new[] { "telarana", "telarana" };
        List<Vector2> mezcla = new List<Vector2>(conPared);
        Barajar(mezcla);
        int colgados = 0;
        foreach (Vector2 c in mezcla)
        {
            if (colgados >= maximoColgados) break;
            if (Cerca(c, colgado, 1.3f) || Cerca(c, evitar, 1.5f)) continue;
            string nombre = colgables[colgados % colgables.Length];
            Sprite s = Temporada.Arte(nombre);
            if (s == null) continue;
            SpriteRenderer sr = Provisional.Crear(raiz.transform, nombre, s, new Color(1f, 1f, 1f, nombre == "telarana" ? 0.8f : 1f), -138);
            bool tela = nombre == "telarana";
            sr.transform.position = new Vector3(c.x, tela ? c.y + 0.85f : c.y + 0.45f, 0f);
            if (tela) sr.transform.localScale = new Vector3(Random.value < 0.5f ? 1.1f : -1.1f, 1.1f, 1f);
            colgado.Add(c);
            colgados++;
        }

        // 3) Rincones: celdas libres con pared arriba y a un costado.
        List<Vector2> rincones = new List<Vector2>();
        foreach (Vector2 c in conPared)
        {
            Vector2Int k = Celda(c);
            bool izq = !libres.Contains(k + Vector2Int.left) && EsPared(c + Vector2.left);
            bool der = !libres.Contains(k + Vector2Int.right) && EsPared(c + Vector2.right);
            if (izq || der) rincones.Add(c);
        }
        Barajar(rincones);
        string[] props = navidad ? new[] { "arbol", "regalos", "muneco_nieve", "arbol", "regalos" }
                                 : new[] { "calabaza_", "velas_", "caldero", "lapida", "fantasma", "calabaza_" };
        List<Vector2> puestos = new List<Vector2>();
        int lucesPuestas = 0;
        foreach (Vector2 c in rincones)
        {
            if (puestos.Count >= maximoRincones) break;
            if (Cerca(c, puestos, 4f) || Cerca(c, evitar, 2.2f)) continue;
            string nombre = props[puestos.Count % props.Length];
            Sprite[] cuadros = nombre.EndsWith("_") ? Temporada.Serie(nombre, 2) : null;
            Sprite s = cuadros != null ? cuadros[0] : Temporada.Arte(nombre);
            if (s == null) continue;
            puestos.Add(c);
            float y = c.y - 0.45f;
            SpriteRenderer sr = Provisional.Crear(raiz.transform, nombre.TrimEnd('_'), s, Color.white, Provisional.OrdenY(y));
            sr.transform.position = new Vector3(c.x, y, 0f);
            if (cuadros != null) animados.Add(new KeyValuePair<SpriteRenderer, Sprite[]>(sr, cuadros));
            if (nombre == "fantasma") { sr.color = new Color(1f, 1f, 1f, 0.85f); flotantes.Add(new KeyValuePair<Transform, float>(sr.transform, y)); }

            // Sombra suave en el piso.
            SpriteRenderer sombra = Provisional.Crear(raiz.transform, "Sombra", Provisional.Circulo, new Color(0f, 0f, 0f, 0.25f), Provisional.OrdenY(y) - 1);
            sombra.transform.position = new Vector3(c.x, y + 0.05f, 0f);
            sombra.transform.localScale = new Vector3(Mathf.Max(0.5f, s.bounds.size.x * 0.9f), 0.25f, 1f);

            // Un brillo de color junto a los árboles y las calabazas (pocas luces: pesan en el celular).
            bool conLuz = nombre == "arbol" || nombre == "calabaza_";
            if (conLuz && lucesPuestas < 3)
            {
                Color color = navidad ? new Color(1f, 0.85f, 0.55f) : new Color(1f, 0.55f, 0.15f);
                luces.Add(NuevaLuz(new Vector2(c.x, y + 0.6f), color, navidad ? 0.55f : 0.7f, navidad ? 2.4f : 2f));
                lucesPuestas++;
            }
        }
    }

    private Light2D NuevaLuz(Vector2 pos, Color color, float intensidad, float radio)
    {
        GameObject g = new GameObject("LuzTemporada");
        g.transform.SetParent(raiz.transform, true);
        g.transform.position = pos;
        Light2D l = g.AddComponent<Light2D>();
        l.lightType = Light2D.LightType.Point;
        l.color = color;
        l.intensity = intensidad;
        l.pointLightOuterRadius = radio;
        l.pointLightInnerRadius = radio * 0.15f;
        l.falloffIntensity = 0.6f;
        return l;
    }

    private void Update()
    {
        if (raiz == null) return;
        float t = Time.time;
        if (cuadrosGuirnalda != null && guirnaldas.Count > 0)
        {
            int cuadro = (int)(t * 1.6f) % 2;
            for (int i = 0; i < guirnaldas.Count; i++)
                if (guirnaldas[i] != null) guirnaldas[i].sprite = cuadrosGuirnalda[(i + cuadro) % 2];
        }
        for (int i = 0; i < animados.Count; i++)
        {
            SpriteRenderer sr = animados[i].Key;
            if (sr == null) continue;
            Sprite[] c = animados[i].Value;
            // Llamas: parpadeo irregular.
            sr.sprite = c[(Mathf.FloorToInt(t * 5f + i * 1.7f) % 3 == 0) ? 1 : 0];
        }
        for (int i = 0; i < flotantes.Count; i++)
        {
            Transform f = flotantes[i].Key;
            if (f == null) continue;
            Vector3 p = f.position;
            f.position = new Vector3(p.x, flotantes[i].Value + 0.15f + Mathf.Sin(t * 2f + i) * 0.12f, p.z);
        }
        for (int i = 0; i < luces.Count; i++)
        {
            Light2D l = luces[i];
            if (l == null) continue;
            float baseInt = Temporada.EsNavidad ? 0.55f : 0.7f;
            l.intensity = baseInt * (0.85f + 0.15f * Mathf.Sin(t * (Temporada.EsNavidad ? 2.5f : 9f) + i * 2f));
        }
    }

    // ------------------------------------------------------------ utilidades
    private static Vector2Int Celda(Vector2 c) { return new Vector2Int(Mathf.FloorToInt(c.x), Mathf.FloorToInt(c.y)); }

    private static bool Cerca(Vector2 c, List<Vector2> lista, float distancia)
    {
        foreach (Vector2 p in lista) if (Vector2.Distance(p, c) < distancia) return true;
        return false;
    }

    private static void Barajar(List<Vector2> lista)
    {
        for (int i = lista.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); Vector2 t = lista[i]; lista[i] = lista[j]; lista[j] = t; }
    }

    /// <summary>¿En ese punto hay pared (el collider del mapa) y no un objeto, personaje, ascensor o ventanal?</summary>
    private static bool EsPared(Vector2 p)
    {
        foreach (Collider2D c in Physics2D.OverlapPointAll(p))
        {
            if (c == null || c.isTrigger) continue;
            if (c.GetComponentInParent<ObjetoReparable>() != null || c.GetComponentInParent<JugadorCenital>() != null ||
                c.GetComponentInParent<DemoledorCenital>() != null || c.GetComponentInParent<EstudianteNPC>() != null ||
                c.GetComponentInParent<AscensorCenital>() != null || c.GetComponentInParent<VentanalCenital>() != null) continue;
            if (c is CompositeCollider2D || c.GetComponent<UnityEngine.Tilemaps.TilemapCollider2D>() != null) return true;
        }
        return false;
    }
}
