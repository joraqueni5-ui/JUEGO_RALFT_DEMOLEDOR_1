using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Nivel final (la fachada) con más vida, a la altura de los pisos:
///  - macetas con plantas que se mecen en algunas repisas (se caen si la repisa se destruye);
///  - palomas posadas en las repisas altas que salen volando cuando el estudiante se acerca (y vuelven después);
///  - la gente de adentro reacciona: al reparar una ventana a veces alguien grita "¡GRACIAS!" con confeti, y al
///    romperse una se escucha un "¡AAAH!"; el estudiante comenta de vez en cuando mientras repara;
///  - la temporada también llega a la fachada: en Navidad guirnaldas de luces en cada piso, coronas, el árbol,
///    el muñeco de nieve y regalos en la vereda; en Halloween guirnaldas naranjas, calabazas en las repisas,
///    telarañas, un fantasma que flota cerca de la terraza y velas en la vereda.
/// Todo es decorado (no choca con nada). En multijugador lo arma el anfitrión y el invitado lo ve por el espejo.
/// InstaladorExtras lo agrega al nivel final.
/// </summary>
public class DetallesFachada : MonoBehaviour
{
    private class Maceta { public SpriteRenderer sr; public RepisaEdificio repisa; public float fase; public bool caida; public Vector3 base0; public float vel; }
    private class Paloma { public SpriteRenderer sr; public Vector3 pos; public bool volando; public Vector2 vel; public float fase, volver; }

    private EdificioAlto edificio;
    private Muneco muneco;
    private Transform raiz;
    private readonly List<Maceta> macetas = new List<Maceta>();
    private readonly List<Paloma> palomas = new List<Paloma>();
    private readonly List<SpriteRenderer> luces = new List<SpriteRenderer>();
    private readonly List<SpriteRenderer> calabazas = new List<SpriteRenderer>();
    private Sprite[] cuadrosLuces, cuadrosCalabaza, cuadrosPaloma, confeti, cuadrosVelas;
    private SpriteRenderer fantasma;
    private Vector3 baseFantasma;
    private float proximoGracias, proximoGrito, proximoComentario;
    private int reparadasSeguidas;

    private static readonly string[] Gracias = { "¡GRACIAS!", "¡ASÍ SE HACE!", "¡VAMOS, TÚ PUEDES!", "¡QUEDÓ COMO NUEVA!", "¡BRAVO!" };
    private static readonly string[] Gritos = { "¡AAAH!", "¡CUIDADO!", "¡MI VENTANA!", "¡NOOO!" };
    private static readonly string[] Comentarios = { "¡Una menos!", "¡Como nueva!", "¡Esta U no se cae!", "¡Sigo subiendo!", "¡No me ganas, demoledor!", "¡Martillo listo!" };

    private IEnumerator Start()
    {
        // Espera a que FachadaCompuesta y EdificioAlto armen las ventanas y repisas.
        for (int i = 0; i < 4; i++) yield return null;
        if (RedJuego.EsInvitadoEnPartida) yield break;
        edificio = EdificioAlto.Instancia;
        if (edificio == null) yield break;
        muneco = Muneco.Local != null ? Muneco.Local : FindAnyObjectByType<Muneco>();
        raiz = new GameObject("DetallesFachada").transform;
        raiz.SetParent(transform, false);

        Random.State antes = Random.state;
        Random.InitState(4242);
        cuadrosPaloma = ArteExtra.Serie("Mejoras/pajaro_", 2);
        confeti = ArteExtra.Serie("Mejoras/confeti_", 4);
        ArmarRepisas();
        ArmarPalomas();
        if (Temporada.Activa) ArmarTemporada();
        Random.state = antes;

        foreach (VentanaEdificio v in FindObjectsByType<VentanaEdificio>(FindObjectsInactive.Exclude))
            if (v != null) v.CambioEstado += AlCambiarVentana;
    }

    private void OnDestroy()
    {
        foreach (VentanaEdificio v in FindObjectsByType<VentanaEdificio>(FindObjectsInactive.Include))
            if (v != null) v.CambioEstado -= AlCambiarVentana;
    }

    // ------------------------------------------------------------ utilidades
    /// <summary>Sprite apoyado con la base en 'pie', de 'alto' unidades de alto.</summary>
    private SpriteRenderer Poner(string nombre, Sprite s, Vector2 pie, float alto, int orden)
    {
        if (s == null) return null;
        SpriteRenderer sr = Provisional.Crear(raiz, nombre, s, Color.white, orden);
        float e = alto / Mathf.Max(0.01f, s.bounds.size.y);
        sr.transform.localScale = new Vector3(e, e, 1f);
        sr.transform.position = new Vector3(pie.x, pie.y - s.bounds.min.y * e, 0f);
        return sr;
    }

    private IEnumerable<RepisaEdificio> Repisas()
    {
        for (int p = 0; p < edificio.Pisos; p++)
            for (int c = 0; c < edificio.columnas; c++)
            {
                RepisaEdificio r = edificio.RepisaEn(p, c);
                if (r != null) yield return r;
            }
    }

    // ------------------------------------------------------------ macetas y palomas
    private void ArmarRepisas()
    {
        Sprite maceta = ArteExtra.Uno("Detalles/maceta");
        if (maceta == null) return;
        bool halloween = Temporada.EsHalloween;
        foreach (RepisaEdificio r in Repisas())
        {
            if (r.piso == 0 || Random.value > 0.28f) continue;
            if (halloween && Random.value < 0.45f) continue;   // en Halloween ahí van calabazas
            float x = r.CentroX + (Random.value < 0.5f ? -1f : 1f) * r.tamano.x * 0.32f;
            SpriteRenderer sr = Poner("Maceta", maceta, new Vector2(x, r.Superficie), 0.34f, 4);
            if (sr == null) continue;
            macetas.Add(new Maceta { sr = sr, repisa = r, fase = Random.value * 6f, base0 = sr.transform.position });
        }
    }

    private void ArmarPalomas()
    {
        if (cuadrosPaloma == null || cuadrosPaloma.Length == 0) return;
        for (int i = 0; i < 4; i++)
        {
            SpriteRenderer sr = Provisional.Crear(raiz, "Paloma", cuadrosPaloma[0], Color.white, 4);
            Paloma p = new Paloma { sr = sr, fase = Random.value * 5f };
            float e = 0.22f / Mathf.Max(0.01f, cuadrosPaloma[0].bounds.size.y);
            sr.transform.localScale = new Vector3(e, e, 1f);
            PosarPaloma(p);
            palomas.Add(p);
        }
    }

    private void PosarPaloma(Paloma p)
    {
        List<RepisaEdificio> altas = new List<RepisaEdificio>();
        foreach (RepisaEdificio r in Repisas()) if (r.piso >= 2 && r.SePuedePisar) altas.Add(r);
        if (altas.Count == 0) { p.sr.enabled = false; p.volver = Time.time + 10f; p.volando = false; return; }
        RepisaEdificio elegida = altas[Random.Range(0, altas.Count)];
        float x = elegida.CentroX + Random.Range(-0.4f, 0.4f) * elegida.tamano.x;
        float alto = p.sr.sprite.bounds.size.y * p.sr.transform.localScale.y;
        p.pos = new Vector3(x, elegida.Superficie + alto * 0.5f, 0f);
        p.sr.transform.position = p.pos;
        p.sr.flipX = Random.value < 0.5f;
        p.sr.sprite = cuadrosPaloma[0];
        p.sr.color = Color.white;
        p.sr.enabled = true;
        p.volando = false;
        p.volver = 0f;
    }

    // ------------------------------------------------------------ temporada
    private void ArmarTemporada()
    {
        Rect lim = edificio.Limites;
        bool navidad = Temporada.EsNavidad;
        cuadrosLuces = Temporada.Serie("guirnalda_", 2);

        // Guirnaldas de luces sobre las ventanas de cada piso, de punta a punta.
        if (cuadrosLuces != null && cuadrosLuces.Length > 0)
        {
            for (int p = 0; p < edificio.Pisos; p++)
            {
                VentanaEdificio v = edificio.VentanaEn(p, 0);
                if (v == null) continue;
                float y = v.Area.yMax + 0.06f;
                float ancho = 0.5f;
                int n = Mathf.CeilToInt((lim.width - 0.3f) / ancho);
                for (int i = 0; i < n; i++)
                {
                    SpriteRenderer sr = Provisional.Crear(raiz, "Guirnalda", cuadrosLuces[(i + p) % cuadrosLuces.Length], Color.white, 3);
                    float e = ancho / Mathf.Max(0.01f, cuadrosLuces[0].bounds.size.x);
                    sr.transform.localScale = new Vector3(e, e, 1f);
                    sr.transform.position = new Vector3(lim.xMin + 0.15f + ancho * (i + 0.5f), y, 0f);
                    luces.Add(sr);
                }
            }
        }

        float suelo = lim.yMin;
        if (navidad)
        {
            // Coronas sobre la ventana del medio de cada sección.
            Sprite corona = Temporada.Arte("corona_pared");
            for (int s = 0; s < edificio.secciones; s++)
            {
                int piso = edificio.PrimerPisoDeSeccion(s) + edificio.PisosDeSeccion(s) - 1;
                VentanaEdificio v = edificio.VentanaEn(piso, edificio.columnas / 2);
                if (v != null && corona != null) Poner("Corona", corona, new Vector2(v.Centro.x, v.Area.yMax + 0.12f), 0.4f, 3);
            }
            Poner("Arbol", Temporada.Arte("arbol"), new Vector2(lim.xMin + 0.55f, suelo), 1.35f, 4);
            Poner("Regalos", Temporada.Arte("regalos"), new Vector2(lim.xMin + 1.25f, suelo), 0.45f, 4);
            Poner("MunecoNieve", Temporada.Arte("muneco_nieve"), new Vector2(lim.xMax - 0.55f, suelo), 0.95f, 4);
        }
        else
        {
            // Calabazas que titilan en algunas repisas, telarañas en las esquinas y un fantasma cerca de la terraza.
            cuadrosCalabaza = Temporada.Serie("calabaza_", 2);
            if (cuadrosCalabaza != null && cuadrosCalabaza.Length > 0)
            {
                foreach (RepisaEdificio r in Repisas())
                {
                    if (r.piso == 0 || Random.value > 0.22f) continue;
                    float x = r.CentroX + (Random.value < 0.5f ? -1f : 1f) * r.tamano.x * 0.3f;
                    SpriteRenderer sr = Poner("Calabaza", cuadrosCalabaza[0], new Vector2(x, r.Superficie), 0.3f, 4);
                    if (sr != null) calabazas.Add(sr);
                }
            }
            Sprite tela = Temporada.Arte("telarana");
            if (tela != null)
            {
                SpriteRenderer t1 = Poner("Telarana", tela, new Vector2(lim.xMin + 0.4f, lim.yMax - 0.8f), 0.8f, 3);
                SpriteRenderer t2 = Poner("Telarana", tela, new Vector2(lim.xMax - 0.4f, lim.yMax - 0.8f), 0.8f, 3);
                if (t2 != null) t2.flipX = true;
                if (t1 != null) t1.flipY = false;
                for (int p = 1; p < edificio.Pisos; p += 2)
                {
                    VentanaEdificio v = edificio.VentanaEn(p, (p * 3) % Mathf.Max(1, edificio.columnas));
                    if (v != null) Poner("TelaranaVentana", tela, new Vector2(v.Area.xMin + 0.18f, v.Area.yMax - 0.36f), 0.36f, 3);
                }
            }
            Sprite fan = Temporada.Arte("fantasma");
            if (fan != null)
            {
                fantasma = Poner("Fantasma", fan, new Vector2(lim.center.x, lim.yMax - 1.6f), 0.6f, 6);
                if (fantasma != null)
                {
                    baseFantasma = fantasma.transform.position;
                    fantasma.color = new Color(1f, 1f, 1f, 0.8f);
                }
            }
            cuadrosVelas = Temporada.Serie("velas_", 2);
            if (cuadrosVelas != null && cuadrosVelas.Length > 0)
            {
                SpriteRenderer v1 = Poner("Velas", cuadrosVelas[0], new Vector2(lim.xMin + 0.5f, suelo), 0.42f, 4);
                SpriteRenderer v2 = Poner("Velas", cuadrosVelas[0], new Vector2(lim.xMax - 0.5f, suelo), 0.42f, 4);
                if (v1 != null) calabazas.Add(v1);
                if (v2 != null) calabazas.Add(v2);
            }
            Poner("Lapida", Temporada.Arte("lapida"), new Vector2(lim.xMin + 1.1f, suelo), 0.42f, 4);
            Poner("Caldero", Temporada.Arte("caldero"), new Vector2(lim.xMax - 1.15f, suelo), 0.42f, 4);
        }
    }

    // ------------------------------------------------------------ reacciones
    private void AlCambiarVentana(VentanaEdificio v)
    {
        if (v == null || IntroFinalJefe.EnCurso) return;
        if (v.Estado == EstadoVentana.Intacta)
        {
            reparadasSeguidas++;
            if (confeti != null && confeti.Length > 0)
                for (int i = 0; i < 6; i++)
                    ParticulaSimple.Crear(new[] { confeti[Random.Range(0, confeti.Length)] }, v.Centro + Random.insideUnitCircle * 0.2f,
                        new Vector2(Random.Range(-1.2f, 1.2f), Random.Range(1.2f, 2.4f)), 0.9f, 6, Color.white, 0.5f, 0.35f, 3f);
            if (Time.time >= proximoGracias && Random.value < 0.35f)
            {
                proximoGracias = Time.time + 5f;
                Burbuja.Decir(Ancla(v.Centro), Gracias[Random.Range(0, Gracias.Length)], Random.value < 0.5f ? Burbuja.Voz.Mujer : Burbuja.Voz.Hombre, 0.6f);
            }
            else if (muneco != null && Time.time >= proximoComentario && reparadasSeguidas >= 3 && Random.value < 0.5f)
            {
                proximoComentario = Time.time + 9f;
                reparadasSeguidas = 0;
                Burbuja.Decir(muneco.transform, Comentarios[Random.Range(0, Comentarios.Length)], Burbuja.Voz.Ninguna, 1.3f);
            }
        }
        else if (Time.time >= proximoGrito && Random.value < 0.25f)
        {
            proximoGrito = Time.time + 6f;
            Burbuja.Decir(Ancla(v.Centro), Gritos[Random.Range(0, Gritos.Length)], Random.value < 0.5f ? Burbuja.Voz.Mujer : Burbuja.Voz.Hombre, 0.6f);
        }
    }

    /// <summary>Punto fijo (temporal) para colgar una burbuja de una ventana.</summary>
    private Transform Ancla(Vector2 donde)
    {
        GameObject g = new GameObject("VozVentana");
        g.transform.SetParent(raiz, false);
        g.transform.position = donde;
        Destroy(g, 4f);
        return g.transform;
    }

    // ------------------------------------------------------------ animación
    private void Update()
    {
        if (raiz == null) return;
        float t = Time.time;

        for (int i = 0; i < macetas.Count; i++)
        {
            Maceta m = macetas[i];
            if (m.sr == null) continue;
            if (!m.caida)
            {
                if (m.repisa != null && !m.repisa.SePuedePisar) { m.caida = true; m.vel = 0f; }
                else
                {
                    m.sr.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * 1.7f + m.fase) * 4f);
                    m.sr.transform.position = m.base0;
                    m.sr.color = Color.white;
                    m.sr.enabled = true;
                    continue;
                }
            }
            // Se cae con la repisa y se pierde por abajo; vuelve cuando la repisa queda firme otra vez (reinicio).
            if (m.sr.enabled)
            {
                m.vel -= 9.8f * Time.deltaTime;
                m.sr.transform.position += new Vector3(0f, m.vel * Time.deltaTime, 0f);
                m.sr.transform.Rotate(0f, 0f, 200f * Time.deltaTime);
                if (m.sr.transform.position.y < edificio.Limites.yMin - 1f) m.sr.enabled = false;
            }
            if (m.repisa != null && m.repisa.SePuedePisar && m.repisa.Estado == EstadoRepisa.Intacta) m.caida = false;
        }

        for (int i = 0; i < palomas.Count; i++)
        {
            Paloma p = palomas[i];
            if (p.sr == null) continue;
            if (!p.volando)
            {
                if (!p.sr.enabled) { if (t >= p.volver) PosarPaloma(p); continue; }
                // Picotea y da saltitos.
                float salto = Mathf.Max(0f, Mathf.Sin(t * 3f + p.fase)) > 0.97f ? 0.03f : 0f;
                p.sr.transform.position = p.pos + new Vector3(0f, salto, 0f);
                if (Mathf.Sin(t * 0.7f + p.fase * 3f) > 0.995f) p.sr.flipX = !p.sr.flipX;
                if (muneco != null && Vector2.Distance(muneco.CentroCuerpo, p.pos) < 1.3f)
                {
                    p.volando = true;
                    float lado = muneco.transform.position.x < p.pos.x ? 1f : -1f;
                    p.vel = new Vector2(lado * Random.Range(1.6f, 2.4f), Random.Range(1.4f, 2.2f));
                    p.sr.flipX = lado < 0f;
                    p.volver = t + Random.Range(14f, 24f);
                }
            }
            else
            {
                p.sr.sprite = cuadrosPaloma[(int)(t * 10f) % cuadrosPaloma.Length];
                p.vel.y += 0.6f * Time.deltaTime;
                p.sr.transform.position += (Vector3)(p.vel * Time.deltaTime);
                if (!edificio.Limites.Contains(p.sr.transform.position) && Mathf.Abs(p.sr.transform.position.y - p.pos.y) > 4f)
                {
                    p.volando = false;
                    p.sr.enabled = false;
                }
                if (t >= p.volver) PosarPaloma(p);
            }
        }

        if (luces.Count > 0 && cuadrosLuces != null)
        {
            int cuadro = (int)(t * 2f);
            for (int i = 0; i < luces.Count; i++) if (luces[i] != null) luces[i].sprite = cuadrosLuces[(i + cuadro) % cuadrosLuces.Length];
        }
        if (calabazas.Count > 0)
        {
            for (int i = 0; i < calabazas.Count; i++)
            {
                SpriteRenderer c = calabazas[i];
                if (c == null) continue;
                float brillo = 0.8f + 0.2f * Mathf.Sin(t * 9f + i * 1.7f) * Mathf.Sin(t * 5.3f + i);
                c.color = new Color(1f, brillo, brillo * 0.85f, 1f);
                if (c.name == "Velas" && cuadrosVelas != null && cuadrosVelas.Length > 1) c.sprite = cuadrosVelas[(int)(t * 6f + i) % cuadrosVelas.Length];
                else if (cuadrosCalabaza != null && cuadrosCalabaza.Length > 1 && c.name == "Calabaza") c.sprite = cuadrosCalabaza[(int)(t * 3f + i) % cuadrosCalabaza.Length];
            }
        }
        if (fantasma != null)
        {
            fantasma.transform.position = baseFantasma + new Vector3(Mathf.Sin(t * 0.4f) * 2.2f, Mathf.Sin(t * 1.3f) * 0.25f, 0f);
            fantasma.flipX = Mathf.Cos(t * 0.4f) < 0f;
            fantasma.color = new Color(1f, 1f, 1f, 0.55f + 0.25f * Mathf.Sin(t * 2f));
        }
    }
}
