using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Objetos sueltos que se mueven: una silla con ruedas que rueda, una pelota que rebota, un cono, un balde, una mochila,
/// una bola de papel... El jugador, el demoledor y los mini villanos los empujan al pasar (el demoledor los manda lejos),
/// y los pisotones, los brincos y las ondas de la furia los hacen volar. Chocan con las paredes y los muebles (rebotan)
/// y frenan solos. No estorban: no tienen colisión, así nadie se queda trabado por uno.
/// Solo los crea quien simula el piso (solo o anfitrión): en multijugador el invitado los ve por el espejo de la red.
/// </summary>
public class ObjetoEmpujable : MonoBehaviour
{
    private static readonly List<ObjetoEmpujable> todos = new List<ObjetoEmpujable>();

    private SpriteRenderer sr, sombra;
    private Vector2 vel;
    private float radio, friccion, rebote, giroPorVelocidad, angulo, altura, velAltura;
    private bool rueda, saltarina;
    private float proximoSonido;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reiniciar() { todos.Clear(); }

    private void OnEnable() { todos.Add(this); }
    private void OnDisable() { todos.Remove(this); }

    /// <summary>Crea un objeto empujable. 'rueda': gira al rodar (pelota); 'saltarina': rebota hacia arriba.</summary>
    public static ObjetoEmpujable Crear(Sprite s, Vector2 pos, float radio, float friccion, bool rueda, bool saltarina, float giro = 0f)
    {
        if (s == null) return null;
        GameObject g = new GameObject("Empujable " + s.name);
        g.transform.position = pos;
        ObjetoEmpujable o = g.AddComponent<ObjetoEmpujable>();
        o.sombra = Provisional.Crear(g.transform, "Sombra", Provisional.Circulo, new Color(0f, 0f, 0f, 0.25f), 0);
        o.sombra.transform.localScale = new Vector3(radio * 2.2f, radio * 0.8f, 1f);
        o.sr = Provisional.Crear(g.transform, "Dibujo", s, Color.white, 0);
        o.radio = radio;
        o.friccion = friccion;
        o.rueda = rueda;
        o.saltarina = saltarina;
        o.rebote = saltarina ? 0.8f : 0.45f;
        o.giroPorVelocidad = giro;
        o.Colocar();
        return o;
    }

    /// <summary>Empuje en área (pisotón, brinco, onda de la furia): todo lo cercano sale volando desde 'centro'.</summary>
    public static void Impulso(Vector2 centro, float alcance, float fuerza)
    {
        for (int i = 0; i < todos.Count; i++)
        {
            ObjetoEmpujable o = todos[i];
            if (o == null) continue;
            Vector2 d = (Vector2)o.transform.position - centro;
            float dist = d.magnitude;
            if (dist > alcance) continue;
            Vector2 n = dist > 0.01f ? d / dist : Random.insideUnitCircle.normalized;
            float k = 1f - dist / alcance;
            o.vel += n * fuerza * (0.4f + 0.6f * k);
            o.velAltura = Mathf.Max(o.velAltura, 3f * k);
        }
    }

    private void Update()
    {
        PisoCenital piso = PisoCenital.Actual;
        if (piso == null || piso.Mapa == null) return;
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        if (dt <= 0f) return;

        // Empujones: cada personaje que lo toca lo aparta (el demoledor con más fuerza).
        foreach (JugadorCenital j in JugadorCenital.Todos)
            if (j != null && j.isActiveAndEnabled && !j.EnElAire) Empujar(j.transform.position, 0.28f, 3.2f);
        foreach (DemoledorCenital d in DemoledorCenital.Todos)
            if (d != null && d.isActiveAndEnabled && d.EnPiso) Empujar(d.transform.position, 0.5f, 7f);
        IReadOnlyList<MiniVillano> minis = MiniVillano.Activos;
        for (int i = 0; i < minis.Count; i++)
            if (minis[i] != null) Empujar(minis[i].transform.position, 0.25f, 2.6f);

        // Movimiento con choque contra paredes y muebles (eje por eje: rebota en el que choca).
        Vector2 p = transform.position;
        if (vel.sqrMagnitude > 0.0004f)
        {
            Vector2 nx = new Vector2(p.x + vel.x * dt, p.y);
            if (Libre(piso.Mapa, nx, new Vector2(Mathf.Sign(vel.x), 0f))) p = nx; else { vel.x = -vel.x * rebote; Golpe(); }
            Vector2 ny = new Vector2(p.x, p.y + vel.y * dt);
            if (Libre(piso.Mapa, ny, new Vector2(0f, Mathf.Sign(vel.y)))) p = ny; else { vel.y = -vel.y * rebote; Golpe(); }
            transform.position = p;
        }
        vel *= Mathf.Exp(-friccion * dt);

        // Saltito (pelota) y giro.
        if (altura > 0f || velAltura > 0f)
        {
            velAltura -= 18f * dt;
            altura += velAltura * dt;
            if (altura <= 0f)
            {
                altura = 0f;
                velAltura = saltarina && velAltura < -1.2f ? -velAltura * 0.55f : 0f;
            }
        }
        float rapidez = vel.magnitude;
        if (rueda) angulo -= vel.x * 260f * dt;
        else angulo = Mathf.Lerp(angulo, Mathf.Clamp(-vel.x * giroPorVelocidad, -25f, 25f), 1f - Mathf.Exp(-8f * dt));
        if (rapidez > 0.4f && !rueda) angulo += Mathf.Sin(Time.time * 30f) * Mathf.Min(rapidez, 3f);   // traqueteo
        Colocar();
    }

    private void Empujar(Vector2 quien, float r, float fuerza)
    {
        Vector2 d = (Vector2)transform.position - quien;
        float dist = d.magnitude;
        float minimo = r + radio;
        if (dist >= minimo) return;
        Vector2 n = dist > 0.01f ? d / dist : Vector2.right;
        // Lo saca de encima y le da velocidad en esa dirección.
        float hacia = Vector2.Dot(vel, n);
        if (hacia < fuerza) vel += n * (fuerza - hacia) * 0.6f;
        if (saltarina && velAltura <= 0f && altura <= 0f) velAltura = 2.2f;
        Golpe();
    }

    private bool Libre(MapaCenital mapa, Vector2 pos, Vector2 dir)
    {
        return mapa.EsTransitable(mapa.CeldaDe(pos + dir * radio));
    }

    private void Golpe()
    {
        if (Time.time < proximoSonido || vel.sqrMagnitude < 2f) return;
        proximoSonido = Time.time + 0.25f;
        GestorAudio.Reproducir(Snd.GolpeObjeto, 0.22f, Random.Range(1.2f, 1.6f));
    }

    private void Colocar()
    {
        int orden = Provisional.OrdenY(transform.position.y - radio);
        sr.sortingOrder = orden;
        sombra.sortingOrder = orden - 1;
        sr.transform.localPosition = new Vector3(0f, altura, 0f);
        sr.transform.localRotation = Quaternion.Euler(0f, 0f, angulo);
        sombra.transform.localPosition = new Vector3(0f, -radio * 0.7f, 0f);
    }
}

/// <summary>Reparte los objetos empujables en cada piso (siempre los mismos lugares). La agrega InstaladorExtras.</summary>
public class ObjetosEmpujablesPiso : MonoBehaviour
{
    private IEnumerator Start()
    {
        for (int i = 0; i < 6; i++) yield return null;
        PisoCenital piso = PisoCenital.Actual;
        if (piso == null || piso.Mapa == null) yield break;
        MapaCenital mapa = piso.Mapa;
        int numero = piso.Definicion != null ? piso.Definicion.numero : 0;

        // (sprite, radio, fricción, rueda, saltarina, giro)
        var tipos = new List<System.Tuple<string, float, float, bool, bool, float>>
        {
            System.Tuple.Create("Detalles/silla_ruedas", 0.3f, 1.4f, false, false, 6f),
            System.Tuple.Create("Detalles/pelota", 0.2f, 0.9f, true, true, 0f),
            System.Tuple.Create("Detalles/cono", 0.22f, 3.5f, false, false, 10f),
            System.Tuple.Create("Peligros/balde", 0.24f, 3f, false, false, 8f),
            System.Tuple.Create("Detalles/mochila", 0.24f, 4f, false, false, 5f),
            System.Tuple.Create("Detalles/bola_papel", 0.14f, 2f, true, false, 0f),
            System.Tuple.Create("Detalles/silla_ruedas", 0.3f, 1.4f, false, false, 6f),
        };

        List<Vector2> celdas = new List<Vector2>(mapa.CentrosTransitables);
        Random.State antes = Random.state;
        Random.InitState(5300 + numero * 29);
        List<Vector2> puestos = new List<Vector2>();
        int k = 0;
        for (int intento = 0; intento < 300 && k < tipos.Count && celdas.Count > 0; intento++)
        {
            Vector2 c = celdas[Random.Range(0, celdas.Count)];
            bool lejos = true;
            foreach (Vector2 p in puestos) if (Vector2.Distance(p, c) < 3.5f) lejos = false;
            if (mapa.spawnJugador != null && Vector2.Distance(c, mapa.spawnJugador.position) < 2f) lejos = false;
            if (mapa.ascensor != null && Vector2.Distance(c, mapa.ascensor.transform.position) < 2f) lejos = false;
            if (mapa.ventanal != null && Vector2.Distance(c, mapa.ventanal.transform.position) < 2.5f) lejos = false;
            if (!lejos) continue;
            var t = tipos[k];
            Sprite s = ArteExtra.Uno(t.Item1);
            k++;
            if (s == null) continue;
            puestos.Add(c);
            ObjetoEmpujable.Crear(s, c, t.Item2, t.Item3, t.Item4, t.Item5, t.Item6);
        }
        Random.state = antes;
    }
}
