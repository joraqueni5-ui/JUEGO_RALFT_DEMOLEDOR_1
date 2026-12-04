using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using DemoledorUnifranz.Game;
using DemoledorUnifranz.UI.Menus;

/// <summary>
/// TUTORIAL (botón TUTORIAL del menú): un nivel aparte, el CAMPO DE PRÁCTICA (ConstructorTutorial), con 4 estaciones en
/// fila separadas por puertas con cinta de obra. Cada puerta se abre ("¡ADELANTE!") solo cuando el jugador hace de verdad lo
/// que enseña la estación, y en el mundo hay indicadores claros: flechas que rebotan, aros en el piso y carteles
/// ("¡REPÁRAME!", "¡AGÁRRALO!", "¡ESQUIVA!", "¡DEFIÉNDELO!", "¡SALIDA!").
///   1) bienvenida (la cámara muestra la arena del demoledor);  2) MUÉVETE;  3) REPARA el escritorio que se rompe;
///   4) PODERES (agarra uno) y DATOS (lee el "?");  5) ¡EL DEMOLEDOR!: entra, esquívalo y repara 3 cosas que rompa;
///   6) BLOQUEO: martilla lo que amenaza antes de que lo golpee;  7) la FURIA;  8) se rinde: corre al ASCENSOR.
/// Las instrucciones cambian según dónde se juega: en PC las teclas dibujadas y en el celular un círculo sobre el control.
/// No se pierde (GestorJuego no quita la última vida ni termina la partida). Al llegar al ascensor: ¡TUTORIAL COMPLETADO!
/// con JUGAR AHORA (la planta baja de verdad) o VOLVER AL MENÚ. InstaladorExtras lo agrega cuando GameSession.Tutorial.
/// </summary>
public class TutorialGuiado : MonoBehaviour
{
    public const string ClaveVisto = "tutorial.visto";
    /// <summary>Definición del CAMPO DE PRÁCTICA (Resources). La arma ConstructorTutorial.</summary>
    public const string RutaDefinicion = "Tutorial/DefinicionTutorial";
    public static bool Visto { get { return PlayerPrefs.GetInt(ClaveVisto, 0) == 1; } }
    public static bool Activo { get; private set; }

    private static TutorialGuiado instancia;

    /// <summary>Lo llama GestorJuego cuando el jugador entra al ascensor abierto.</summary>
    public static void AlLlegarAlAscensor()
    {
        if (instancia != null) instancia.llegoAscensor = true;
    }

    private const int Pasos = 8;

    // Geometría del campo de práctica (ver ConstructorTutorial.Mapa): puertas en x = 10, 19 y 29; y = 5 a 7.
    private static readonly float[] PuertasX = { 10.5f, 19.5f, 29.5f };
    private const float PuertaY = 6f;
    private static readonly Vector2 PuntoPoder = new Vector2(23.5f, 7.5f);
    private static readonly Vector2 PuntoDato = new Vector2(26.5f, 4.5f);
    private static readonly Vector2 CentroArena = new Vector2(38f, 5.5f);

    private bool tactil, campo, llegoAscensor;
    private PisoCenital piso;
    private JugadorCenital jugador;
    private GestorJuego gestor;
    private readonly List<Behaviour> apagados = new List<Behaviour>();
    private readonly List<DemoledorCenital> demoledores = new List<DemoledorCenital>();

    // Interfaz
    private Canvas canvas;
    private RectTransform panel, filaTeclas, resaltado;
    private Text textoPaso, textoInstruccion, textoPista, textoSeguir, textoProgreso;
    private Image imgResaltado;
    private GameObject pantallaFinal, botonSaltar;
    private Font fuente;
    private Sprite spTecla;
    private float aparicion;

    private int reparadas;

    // ------------------------------------------------------------ indicadores en el mundo
    private class Marca
    {
        public GameObject raiz;
        public Transform flecha;
        public SpriteRenderer aro;
        public TextMesh texto, sombra;
        public Vector2 punto, dir, desfase;
        public Transform sigue;
        public Color color;
    }

    private class Barrera
    {
        public GameObject raiz;
        public BoxCollider2D col;
        public readonly List<SpriteRenderer> partes = new List<SpriteRenderer>();
        public SpriteRenderer candado;
        public Vector2 centro;
        public bool abierta;
        public float inicioApertura;
    }

    private readonly List<Marca> marcas = new List<Marca>();
    private readonly List<Barrera> barreras = new List<Barrera>();
    private readonly Dictionary<ObjetoReparable, Marca> marcasObjetos = new Dictionary<ObjetoReparable, Marca>();
    private readonly List<ObjetoReparable> objetosArena = new List<ObjetoReparable>();
    private bool vigilarArena;
    private Marca marcaDemoledor;

    private static readonly Color Amarillo = new Color(1f, 0.85f, 0.2f);
    private static readonly Color Verde = new Color(0.45f, 1f, 0.5f);
    private static readonly Color Rojo = new Color(1f, 0.35f, 0.28f);
    private static readonly Color Naranja = new Color(1f, 0.6f, 0.15f);
    private static readonly Color Celeste = new Color(0.5f, 0.9f, 1f);

    private void Awake() { Activo = true; instancia = this; }

    private void OnDestroy()
    {
        Activo = false;
        if (instancia == this) instancia = null;
        CamaraPisoCenital.SoltarEnfoque();
        foreach (Marca m in marcas) if (m != null && m.raiz != null) Destroy(m.raiz);
        foreach (Barrera b in barreras) if (b != null && b.raiz != null) Destroy(b.raiz);
    }

    private IEnumerator Start()
    {
        tactil = ControlesTactiles.DebeMostrarse;
        gestor = FindAnyObjectByType<GestorJuego>();
        // Espera a que el piso y el instalador terminen de armar todo.
        yield return null;
        yield return null;
        piso = PisoCenital.Actual;
        jugador = JugadorCenital.Local != null ? JugadorCenital.Local : FindAnyObjectByType<JugadorCenital>();
        campo = piso != null && piso.Definicion != null && piso.Definicion.name == "DefinicionTutorial";
        Calmar();
        CrearInterfaz();
        foreach (ObjetoReparable o in FindObjectsByType<ObjetoReparable>(FindObjectsInactive.Exclude))
        {
            if (o == null) continue;
            o.CambioEstado += AlCambiarObjeto;
            if (!campo || o.Centro.x > PuertasX[2]) objetosArena.Add(o);
        }
        if (campo) foreach (float x in PuertasX) barreras.Add(CrearBarrera(new Vector2(x, PuertaY)));
        yield return StartCoroutine(Guion());
    }

    // ------------------------------------------------------------ calma (sin minis, peligros ni demoledor)
    private void Calmar()
    {
        Apagar(GetComponent<GestorMiniVillanos>());
        foreach (GestorMiniVillanos g in FindObjectsByType<GestorMiniVillanos>(FindObjectsInactive.Exclude)) Apagar(g);
        foreach (PeligrosPiso p in FindObjectsByType<PeligrosPiso>(FindObjectsInactive.Exclude)) Apagar(p);
        foreach (GestorPotenciadoresExtra p in FindObjectsByType<GestorPotenciadoresExtra>(FindObjectsInactive.Exclude)) Apagar(p);
        foreach (DemoledorCenital d in FindObjectsByType<DemoledorCenital>(FindObjectsInactive.Exclude))
        {
            if (d == null || !d.enabled) continue;
            d.enabled = false;
            demoledores.Add(d);
        }
    }

    private void Apagar(Behaviour b)
    {
        if (b == null || !b.enabled) return;
        b.enabled = false;
        apagados.Add(b);
    }

    private DemoledorCenital SoltarDemoledor()
    {
        DemoledorCenital primero = null;
        foreach (DemoledorCenital d in demoledores)
        {
            if (d == null) continue;
            d.enabled = true;
            if (primero == null) primero = d;
        }
        demoledores.Clear();
        return primero;
    }

    // ------------------------------------------------------------ guion
    private IEnumerator Guion()
    {
        string nombre = Personajes.Actual != null ? Personajes.Actual.nombre : "";
        string carrera = Personajes.Actual != null ? Personajes.Actual.carrera : "";

        // 1) Bienvenida y vistazo a la arena.
        Mostrar(1, "¡BIENVENIDO AL CAMPO DE PRÁCTICA" + (string.IsNullOrEmpty(nombre) ? "" : ", " + nombre.ToUpperInvariant()) + "!",
            "EL DEMOLEDOR quiere destruir la U. Aquí aprenderás a detenerlo: cada estación te enseña algo y su puerta se abre cuando lo logras.",
            null, null);
        yield return EsperarSeguir();
        if (campo)
        {
            JugadorCenital.EntradaBloqueada = true;
            CamaraPisoCenital.Enfocar(CentroArena, 1.05f);
            Marca aviso = CrearMarca(CentroArena + new Vector2(0f, 0.6f), Vector2.down, "AQUÍ TE ESPERA\n¡EL DEMOLEDOR!", Rojo, false, false, 0.55f);
            Mostrar(1, "Al final del recorrido está <color=#FF6B5A>LA ARENA</color>", "Primero practica en las estaciones 1, 2 y 3. ¡Luego te toca enfrentarlo!", null, null);
            yield return new WaitForSeconds(3f);
            QuitarMarca(aviso);
            CamaraPisoCenital.SoltarEnfoque();
            yield return new WaitForSeconds(0.6f);
            JugadorCenital.EntradaBloqueada = false;
        }

        // 2) MUÉVETE.
        if (tactil)
            Mostrar(2, "MUÉVETE con el <color=#FFD54A>JOYSTICK</color>",
                "Pon el pulgar en la parte izquierda de la pantalla y arrástralo hacia donde quieras ir.", null, new Vector2(0.13f, 0.22f));
        else
            Mostrar(2, "MUÉVETE con las teclas", "También sirven las flechas del teclado. Camina por la estación 1.",
                new[] { "W", "A", "S", "D" }, null);
        float recorrido = 0f;
        Vector2 antes = jugador != null ? (Vector2)jugador.transform.position : Vector2.zero;
        while (recorrido < 5f)
        {
            if (jugador != null)
            {
                Vector2 ahora = jugador.transform.position;
                recorrido += (ahora - antes).magnitude;
                antes = ahora;
                MarcarProgreso(Mathf.Clamp01(recorrido / 5f));
            }
            yield return null;
        }
        Bien();
        yield return AbrirYCruzar(0, "¡Bien! Cruza la puerta hacia la estación 2");

        // 3) REPARA.
        ObjetoReparable roto = ObjetoEnEstacion(PuertasX[0], PuertasX[1]);
        if (roto == null) roto = ObjetoCercano();
        Marca marcaRoto = null;
        if (roto != null)
        {
            while (roto.Estado != EstadoObjeto.Roto && roto.Danar()) { }
            GestorAudio.Reproducir(Snd.Martillazo);
            GestorAudio.Reproducir(SndExtra.ChoqueMuro, 0.5f);
            CamaraPisoCenital.Temblar(0.08f, 0.25f);
            TextoFlotante.Mostrar(roto.Centro + Vector2.up * 1.2f, "¡CRACK!", Rojo, 1.4f);
            marcaRoto = CrearMarca(roto.Centro + new Vector2(0f, 0.5f), Vector2.down, "¡REPÁRAME!", Amarillo, true, true, 0.45f);
        }
        if (tactil)
            Mostrar(3, "¡SE ROMPIÓ! Acércate y toca el <color=#FFD54A>MARTILLO</color>",
                "Sigue la flecha. Cada martillazo lo arregla un poco: dale hasta que quede como nuevo.", null, new Vector2(0.9f, 0.18f));
        else
            Mostrar(3, "¡SE ROMPIÓ! Acércate y repara con", "Sigue la flecha. Cada martillazo lo arregla un poco: dale hasta que quede como nuevo.",
                new[] { "ENTER" }, null);
        float limite = Time.time + 120f;
        while (roto != null && roto.Estado != EstadoObjeto.Intacto && Time.time < limite) yield return null;
        QuitarMarca(marcaRoto);
        Bien();
        yield return AbrirYCruzar(1, "¡Como nuevo! Sigue a la estación 3");

        // 4) PODERES y DATOS.
        PoderPiso datosPoder = ElegirPoder();
        PoderRecogible poder = null;
        Marca marcaPoder = null;
        if (datosPoder != null)
        {
            Vector2 donde = campo ? PuntoPoder : (jugador != null ? jugador.Centro + Vector2.right * 2.5f : Vector2.zero);
            float radio = piso != null && piso.Definicion != null ? piso.Definicion.radioRecogidaPoder : 0.6f;
            poder = PoderRecogible.Crear(datosPoder, donde, 9999f, 0f, radio);
            marcaPoder = CrearMarca(donde + new Vector2(0f, 0.35f), Vector2.down, "¡AGÁRRALO!", Verde, true, true, 0.45f);
            Mostrar(4, "¡UN <color=#7CFF8A>PODER</color>! Pásale por encima",
                "En cada piso aparecen poderes: " + datosPoder.nombre + " = " + datosPoder.etiquetaHud + ". ¡Agárralos antes de que desaparezcan!", null, null);
            limite = Time.time + 60f;
            while (poder != null && Time.time < limite) yield return null;
            QuitarMarca(marcaPoder);
            Bien();
            yield return new WaitForSeconds(0.9f);
        }
        if (campo && piso != null && piso.InfoTotal > 0)
        {
            Marca marcaDato = CrearMarca(PuntoDato + new Vector2(0f, 0.35f), Vector2.down, "¡LÉEME!", Celeste, true, true, 0.45f);
            Mostrar(4, "Párate sobre el <color=#FFD54A>?</color> para leer un DATO ÚTIL",
                "Los \"?\" cuentan cosas de la U y dan puntos. Leerlos todos te da una estrella.", null, null);
            limite = Time.time + 60f;
            while (piso.InfoLeidasCuenta < 1 && Time.time < limite) yield return null;
            QuitarMarca(marcaDato);
            Bien();
            yield return new WaitForSeconds(2.2f);
        }
        yield return AbrirYCruzar(2, "¡Listo! Entra a <color=#FF6B5A>LA ARENA</color>... si te atreves");

        // 5) ¡EL DEMOLEDOR!
        reparadas = 0;
        Mostrar(5, "¡AHÍ VIENE <color=#FF6B5A>EL DEMOLEDOR</color>!", "Entra rompiendo la pared. ¡Prepárate!", null, null);
        GestorAudio.Reproducir(SndExtra.AlarmaAparicion);
        JugadorCenital.EntradaBloqueada = true;
        if (campo) CamaraPisoCenital.Enfocar(new Vector2(CentroArena.x, 7f), 1.05f);
        yield return new WaitForSeconds(0.8f);
        DemoledorCenital villano = SoltarDemoledor();
        yield return new WaitForSeconds(3f);
        CamaraPisoCenital.SoltarEnfoque();
        JugadorCenital.EntradaBloqueada = false;
        if (villano != null)
        {
            marcaDemoledor = CrearMarca(Vector2.zero, Vector2.down, "¡ESQUIVA!", Rojo, false, false, 0.5f);
            marcaDemoledor.sigue = villano.transform;
            marcaDemoledor.desfase = new Vector2(0f, 2.3f);
        }
        vigilarArena = true;
        Mostrar(5, "¡ESQUÍVALO y REPARA lo que rompa!",
            "Si te golpea pierdes una vida. Cada reparación le baja <color=#FFD54A>ENERGÍA</color> (la barra de arriba). Repara 3 cosas.", null, null);
        limite = Time.time + 90f;
        while (reparadas < 3 && Time.time < limite && !Rendido)
        {
            MarcarProgreso(reparadas / 3f, Mathf.Min(reparadas, 3) + " / 3");
            yield return null;
        }
        MarcarProgreso(1f, "3 / 3");
        Bien();
        yield return new WaitForSeconds(0.8f);

        // 6) BLOQUEO.
        if (!Rendido && piso != null)
        {
            int bloqueosAntes = piso.BloqueosTotales;
            Mostrar(6, "¡BLOQUÉALO! Si ves <color=#FFA030>¡DEFIÉNDELO!</color> sobre algo...",
                "...es que el demoledor va a golpearlo: corre y martíllalo ANTES de que lo haga. ¡Lo dejas mareado!",
                tactil ? null : new[] { "ENTER" }, tactil ? (Vector2?)new Vector2(0.9f, 0.18f) : null);
            limite = Time.time + 40f;
            while (piso.BloqueosTotales <= bloqueosAntes && Time.time < limite && !Rendido) yield return null;
            if (piso.BloqueosTotales > bloqueosAntes) Bien();
            else
            {
                Mostrar(6, "¡Casi! Ya le agarrarás la mano", "Bloquear da muchos puntos y llena tu furia más rápido.", null, null);
                GestorAudio.Reproducir(Snd.PoderRecoger, 0.4f);
            }
            yield return new WaitForSeconds(1.5f);
        }

        // 7) LA FURIA.
        IraEstudiante ira = jugador != null ? jugador.ira : null;
        if (ira != null && !Rendido)
        {
            ira.Sumar(100f);
            if (tactil)
                Mostrar(7, "¡TU <color=#7CF0FF>FURIA</color> ESTÁ LLENA! Toca el botón del <color=#FFD54A>RAYO</color>",
                    "Se llena reparando y bloqueando. La furia de " + (string.IsNullOrEmpty(carrera) ? "tu carrera" : carrera) + " te hace imparable unos segundos.",
                    null, new Vector2(0.76f, 0.14f));
            else
                Mostrar(7, "¡TU <color=#7CF0FF>FURIA</color> ESTÁ LLENA! Apriétalas juntas:",
                    "Se llena reparando y bloqueando. La furia de " + (string.IsNullOrEmpty(carrera) ? "tu carrera" : carrera) + " te hace imparable unos segundos.",
                    new[] { "K", "+", "L" }, null);
            limite = Time.time + 60f;
            while (!ira.EstaActiva && Time.time < limite && !Rendido) yield return null;
            if (ira.EstaActiva)
            {
                Mostrar(7, "¡ESO ES! ¡Con la furia nadie te para!", "Martillas rapidísimo y cada martillazo asusta al demoledor. ¡Aprovéchala!", null, null);
                yield return new WaitForSeconds(5f);
            }
        }

        // 8) Se rinde: al ASCENSOR.
        if (piso != null) piso.AgotarEnergia();
        if (marcaDemoledor != null) { marcaDemoledor.texto.text = marcaDemoledor.sombra.text = "¡SE RINDIÓ!"; marcaDemoledor.texto.color = Verde; }
        Mostrar(8, "¡SU ENERGÍA LLEGÓ A <color=#7CFF8A>0</color>! ¡SE RINDIÓ!",
            "Así se gana cada piso: repara hasta dejarlo sin energía. Cuando se vaya, se abre el ascensor.", null, null);
        GestorAudio.Reproducir(Snd.JingleVictoria, 0.7f);
        limite = Time.time + 15f;
        while (piso != null && !piso.DemoledorSalio && Time.time < limite) yield return null;
        if (piso != null && !piso.DemoledorSalio) piso.DemoledorSeFue();
        QuitarMarca(marcaDemoledor);
        marcaDemoledor = null;
        vigilarArena = false;
        LimpiarMarcasObjetos();
        Marca marcaSalida = null;
        if (piso != null && piso.Mapa != null && piso.Mapa.ascensor != null)
            marcaSalida = CrearMarca((Vector2)piso.Mapa.ascensor.transform.position + new Vector2(-0.6f, 0f), Vector2.right, "¡SALIDA!", Verde, true, true, 0.5f);
        Mostrar(8, "¡CORRE AL <color=#7CFF8A>ASCENSOR</color>!", "Sigue la flecha: el ascensor te lleva al siguiente piso.", null, null);
        limite = Time.time + 90f;
        bool festejo = false;
        while (!llegoAscensor && Time.time < limite)
        {
            if (!festejo && piso != null && piso.Terminado)
            {
                festejo = true;
                QuitarMarca(marcaSalida);
                marcaSalida = null;
                Mostrar(8, "<color=#7CFF8A>¡LO LOGRASTE!</color>", "¡Salvaste el campo de práctica!", null, null);
            }
            yield return null;
        }
        QuitarMarca(marcaSalida);

        // ¡Completado!
        PlayerPrefs.SetInt(ClaveVisto, 1);
        PlayerPrefs.Save();
        OcultarProgreso();
        panel.gameObject.SetActive(false);
        MostrarFinal();
    }

    private bool Rendido { get { return piso != null && piso.Rendido; } }

    /// <summary>Abre la puerta 'i' (cinta que cae y "¡ADELANTE!"), señala la salida y espera a que el jugador la cruce.</summary>
    private IEnumerator AbrirYCruzar(int i, string texto)
    {
        yield return new WaitForSeconds(0.6f);
        if (!campo || i >= barreras.Count) yield break;
        Barrera b = barreras[i];
        AbrirBarrera(b);
        Marca m = CrearMarca(b.centro + new Vector2(-0.7f, 0f), Vector2.right, "¡ADELANTE!", Verde, false, true, 0.45f);
        if (textoInstruccion != null) textoInstruccion.text = texto;
        if (textoPista != null) textoPista.text = "";
        float limite = Time.time + 120f;
        while (jugador != null && jugador.transform.position.x < b.centro.x + 0.9f && Time.time < limite) yield return null;
        QuitarMarca(m);
        GestorAudio.Reproducir(Snd.MenuConfirmar, 0.6f);
    }

    private IEnumerator EsperarSeguir()
    {
        float desde = Time.unscaledTime + 1.2f;
        textoSeguir.text = tactil ? "TOCA LA PANTALLA PARA SEGUIR" : "PRESIONA ESPACIO O HAZ CLIC PARA SEGUIR";
        textoSeguir.enabled = false;
        while (true)
        {
            if (Time.unscaledTime >= desde)
            {
                textoSeguir.enabled = true;
                if (!Pausado && AlgoPulsado()) break;
            }
            yield return null;
        }
        textoSeguir.enabled = false;
        GestorAudio.Reproducir(Snd.PoderRecoger, 0.5f);
    }

    private bool Pausado { get { return gestor != null && gestor.EstaEnPausa; } }

    private static bool AlgoPulsado()
    {
        Keyboard k = Keyboard.current;
        if (k != null && (k.spaceKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame)) return true;
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) return true;
        if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame) return true;
        if (Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame) return true;
        return false;
    }

    private void AlCambiarObjeto(ObjetoReparable o)
    {
        if (o != null && o.Estado == EstadoObjeto.Intacto && vigilarArena) reparadas++;
    }

    /// <summary>Un reparable entre dos puertas (la estación 2).</summary>
    private ObjetoReparable ObjetoEnEstacion(float desdeX, float hastaX)
    {
        if (!campo) return null;
        foreach (ObjetoReparable o in FindObjectsByType<ObjetoReparable>(FindObjectsInactive.Exclude))
            if (o != null && o.Centro.x > desdeX && o.Centro.x < hastaX) return o;
        return null;
    }

    private ObjetoReparable ObjetoCercano()
    {
        ObjetoReparable mejor = null;
        float dist = float.MaxValue;
        Vector2 desde = jugador != null ? jugador.Centro : Vector2.zero;
        foreach (ObjetoReparable o in FindObjectsByType<ObjetoReparable>(FindObjectsInactive.Exclude))
        {
            if (o == null || o.Estado != EstadoObjeto.Intacto) continue;
            float d = Vector2.Distance(desde, o.Centro);
            if (d < 1.5f) d += 4f;   // ni pegado ni lejísimos: que tenga que caminar un poco
            if (d < dist) { dist = d; mejor = o; }
        }
        return mejor;
    }

    /// <summary>El poder de práctica: reparación total (o invencible, o el primero que tenga el piso).</summary>
    private PoderPiso ElegirPoder()
    {
        DefinicionPiso d = piso != null ? piso.Definicion : null;
        if (d == null || d.poderes == null || d.poderes.Length == 0) return null;
        foreach (PoderPiso p in d.poderes) if (p != null && p.tipo == TipoPoder.ReparacionTotal) return p;
        foreach (PoderPiso p in d.poderes) if (p != null && p.tipo == TipoPoder.Invulnerabilidad) return p;
        foreach (PoderPiso p in d.poderes) if (p != null) return p;
        return null;
    }

    private void Bien()
    {
        GestorAudio.Reproducir(Snd.PoderRecoger);
        if (textoInstruccion != null) textoInstruccion.text = "<color=#7CFF8A>¡MUY BIEN!</color>";
        if (textoPista != null) textoPista.text = "";
        PonerTeclas(null);
        Resaltar(null);
        OcultarProgreso();
        if (jugador != null) TextoFlotante.Mostrar(jugador.Centro + Vector2.up * 1.4f, "¡MUY BIEN!", Verde, 1.3f);
    }

    // ------------------------------------------------------------ barreras (puertas con cinta de obra)
    private Barrera CrearBarrera(Vector2 c)
    {
        Barrera b = new Barrera();
        b.centro = c;
        b.raiz = new GameObject("BarreraTutorial");
        b.raiz.transform.position = c;
        b.col = b.raiz.AddComponent<BoxCollider2D>();
        b.col.size = new Vector2(0.8f, 2f);

        Sprite cinta = ArteExtra.Uno("Detalles/cinta_obra");
        if (cinta == null) cinta = Provisional.Cuadrado;
        float[] angulos = { 90f, 62f, 118f };
        for (int i = 0; i < angulos.Length; i++)
        {
            SpriteRenderer sr = Provisional.Crear(b.raiz.transform, "Cinta", cinta, cinta == Provisional.Cuadrado ? Amarillo : Color.white, 3200 + i);
            sr.transform.localRotation = Quaternion.Euler(0f, 0f, angulos[i]);
            float largo = i == 0 ? 2.1f : 2.3f;
            sr.transform.localScale = new Vector3(largo / Mathf.Max(0.01f, cinta.bounds.size.x), 1.1f, 1f);
            b.partes.Add(sr);
        }
        Sprite cono = ArteExtra.Uno("Detalles/cono");
        if (cono != null)
        {
            for (int i = -1; i <= 1; i += 2)
            {
                SpriteRenderer sr = Provisional.Crear(b.raiz.transform, "Cono", cono, Color.white, 3210);
                sr.transform.localPosition = new Vector3(0f, i * 1.05f, 0f);
                sr.transform.localScale = new Vector3(0.7f, 0.7f, 1f);
                b.partes.Add(sr);
            }
        }
        b.candado = Provisional.Crear(b.raiz.transform, "Candado", Provisional.Candado, Color.white, 3220);
        b.candado.transform.localScale = new Vector3(0.8f, 0.8f, 1f);
        return b;
    }

    private void AbrirBarrera(Barrera b)
    {
        if (b == null || b.abierta) return;
        b.abierta = true;
        b.inicioApertura = Time.time;
        if (b.col != null) b.col.enabled = false;
        GestorAudio.Reproducir(SndExtra.IraLista, 0.6f);
        TextoFlotante.Mostrar(b.centro + Vector2.up * 1.6f, "¡ADELANTE!", Verde, 1.6f);
        CamaraPisoCenital.Temblar(0.04f, 0.15f);
    }

    // ------------------------------------------------------------ flechas, aros y carteles en el mundo
    /// <summary>
    /// Indicador en el mundo: una flecha que apunta (dir) a 'punto' y rebota, un aro que late en el piso y un cartel.
    /// </summary>
    private Marca CrearMarca(Vector2 punto, Vector2 dir, string texto, Color color, bool conAro, bool conFlecha, float altura)
    {
        Marca m = new Marca();
        m.punto = punto;
        m.dir = dir.sqrMagnitude > 0.001f ? dir.normalized : Vector2.down;
        m.color = color;
        m.raiz = new GameObject("MarcaTutorial");
        if (conFlecha)
        {
            Sprite s = ArteExtra.Uno("Mejoras/flecha_guia");
            SpriteRenderer f = Provisional.Crear(m.raiz.transform, "Flecha", s != null ? s : Provisional.Circulo, s != null ? Color.white : color, 4800);
            f.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(m.dir.y, m.dir.x) * Mathf.Rad2Deg);
            m.flecha = f.transform;
        }
        if (conAro)
        {
            Sprite a = ArteExtra.Uno("Efectos/aro_pisoton");
            m.aro = Provisional.Crear(m.raiz.transform, "Aro", a != null ? a : Provisional.Aro, color, -90);
        }
        if (!string.IsNullOrEmpty(texto))
        {
            m.sombra = Provisional.CrearTexto(m.raiz.transform, "Sombra", texto, altura, new Color(0.03f, 0.04f, 0.1f, 0.9f), 4805);
            m.texto = Provisional.CrearTexto(m.raiz.transform, "Texto", texto, altura, color, 4806);
        }
        marcas.Add(m);
        PosicionarMarca(m);
        return m;
    }

    private void QuitarMarca(Marca m)
    {
        if (m == null) return;
        marcas.Remove(m);
        if (m.raiz != null) Destroy(m.raiz);
    }

    private void PosicionarMarca(Marca m)
    {
        if (m.sigue != null) m.punto = (Vector2)m.sigue.position + m.desfase;
        float t = Time.time;
        float rebote = Mathf.Abs(Mathf.Sin(t * 5f)) * 0.3f;
        Vector2 posFlecha = m.punto - m.dir * (0.95f + rebote);
        if (m.flecha != null)
        {
            m.flecha.position = posFlecha;
            float e = 0.95f + 0.08f * Mathf.Sin(t * 9f);
            m.flecha.localScale = new Vector3(e, e, 1f);
        }
        if (m.aro != null)
        {
            Vector2 centroAro = m.dir.y < -0.5f ? m.punto + Vector2.down * 0.35f : m.punto;
            float p = (t * 1.2f) % 1f;
            float s = Mathf.Lerp(0.6f, 1.4f, p);
            m.aro.transform.position = centroAro;
            m.aro.transform.localScale = new Vector3(s, s * 0.6f, 1f);
            Color c = m.color; c.a = (1f - p) * 0.9f;
            m.aro.color = c;
        }
        if (m.texto != null)
        {
            Vector2 posTexto = m.flecha != null ? posFlecha + new Vector2(0f, m.dir.y < -0.5f ? 0.9f : 0.85f) : m.punto;
            float latido = 1f + 0.06f * Mathf.Sin(t * 6f);
            m.texto.transform.position = posTexto;
            m.texto.transform.localScale = new Vector3(latido, latido, 1f);
            m.sombra.transform.position = posTexto + new Vector2(0.05f, -0.05f);
            m.sombra.transform.localScale = m.texto.transform.localScale;
        }
    }

    /// <summary>En la arena: "¡REPÁRAME!" sobre lo roto y "¡DEFIÉNDELO!" sobre lo que el demoledor va a golpear.</summary>
    private void VigilarObjetos()
    {
        foreach (ObjetoReparable o in objetosArena)
        {
            if (o == null) continue;
            bool amenazado = o.Amenazado;
            bool ver = amenazado || o.Estado != EstadoObjeto.Intacto;
            Marca m;
            bool tiene = marcasObjetos.TryGetValue(o, out m);
            if (ver && !tiene)
            {
                m = CrearMarca(o.Centro + new Vector2(0f, 0.5f), Vector2.down, "", Amarillo, false, true, 0.36f);
                m.sombra = Provisional.CrearTexto(m.raiz.transform, "Sombra", "", 0.36f, new Color(0.03f, 0.04f, 0.1f, 0.9f), 4805);
                m.texto = Provisional.CrearTexto(m.raiz.transform, "Texto", "", 0.36f, Amarillo, 4806);
                marcasObjetos[o] = m;
                tiene = true;
            }
            else if (!ver && tiene)
            {
                QuitarMarca(m);
                marcasObjetos.Remove(o);
                continue;
            }
            if (!tiene) continue;
            string texto = amenazado ? "¡DEFIÉNDELO!" : "¡REPÁRAME!";
            Color color = amenazado ? Naranja : Amarillo;
            if (m.texto.text != texto) { m.texto.text = texto; m.sombra.text = texto; }
            m.texto.color = color;
            m.color = color;
        }
    }

    private void LimpiarMarcasObjetos()
    {
        foreach (KeyValuePair<ObjetoReparable, Marca> kv in marcasObjetos) QuitarMarca(kv.Value);
        marcasObjetos.Clear();
    }

    private void Update()
    {
        if (vigilarArena) VigilarObjetos();
        for (int i = marcas.Count - 1; i >= 0; i--)
        {
            Marca m = marcas[i];
            if (m == null || m.raiz == null) { marcas.RemoveAt(i); continue; }
            PosicionarMarca(m);
        }
        foreach (Barrera b in barreras)
        {
            if (b == null || b.raiz == null) continue;
            if (!b.abierta)
            {
                if (b.candado != null)
                    b.candado.transform.localPosition = new Vector3(0f, 0.05f * Mathf.Sin(Time.time * 3f), 0f);
                continue;
            }
            // La cinta se suelta y cae; el candado salta y se desvanece.
            float k = Mathf.Clamp01((Time.time - b.inicioApertura) / 0.7f);
            foreach (SpriteRenderer sr in b.partes)
            {
                if (sr == null) continue;
                Color c = sr.color; c.a = 1f - k; sr.color = c;
                Vector3 p = sr.transform.localPosition;
                sr.transform.localPosition = new Vector3(p.x, p.y - Time.deltaTime * 1.5f, 0f);
            }
            if (b.candado != null)
            {
                b.candado.transform.localPosition = new Vector3(0f, k * 1.2f, 0f);
                b.candado.transform.localScale = Vector3.one * (0.8f + k * 0.5f);
                Color c = b.candado.color; c.a = 1f - k; b.candado.color = c;
            }
            if (k >= 1f) b.raiz.SetActive(false);
        }

        if (canvas != null)
        {
            bool ocultar = gestor != null && (gestor.EstaEnPausa || gestor.PartidaTerminada);
            if (canvas.enabled == ocultar) canvas.enabled = !ocultar;
        }
        if (panel != null && panel.gameObject.activeSelf)
        {
            float k = Mathf.Clamp01((Time.unscaledTime - aparicion) / 0.25f);
            float s = k < 1f ? Mathf.Lerp(0.85f, 1f, 1f - (1f - k) * (1f - k)) : 1f;
            panel.localScale = new Vector3(s, s, 1f);
            if (textoSeguir != null && textoSeguir.enabled)
                textoSeguir.color = new Color(1f, 0.85f, 0.3f, 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 3.5f)));
        }
        if (resaltado != null && resaltado.gameObject.activeSelf)
        {
            float p = (Time.unscaledTime * 1.3f) % 1f;
            resaltado.localScale = Vector3.one * Mathf.Lerp(0.7f, 1.25f, p);
            imgResaltado.color = new Color(1f, 0.85f, 0.25f, 1f - p);
        }
        if (filaTeclas != null && filaTeclas.gameObject.activeSelf)
        {
            // Las teclas se "aprietan" al ritmo, para que se note que son teclas.
            for (int i = 0; i < filaTeclas.childCount; i++)
            {
                Transform h = filaTeclas.GetChild(i);
                bool hundida = ((Time.unscaledTime * 1.4f + i * 0.25f) % 1f) < 0.18f;
                Image im = h.GetComponent<Image>();
                if (im != null && spTecla != null) im.sprite = hundida ? (ArteExtra.Uno("Ira/tecla_presionada") ?? spTecla) : spTecla;
                Text tx = h.GetComponentInChildren<Text>();
                if (tx != null) tx.rectTransform.anchoredPosition = new Vector2(0f, hundida ? -2f : 10f);
            }
        }
    }

    // ------------------------------------------------------------ interfaz
    private void CrearInterfaz()
    {
        fuente = FabricaUIArcade.Fuente;
        if (fuente == null) fuente = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        spTecla = ArteExtra.Uno("Ira/tecla");

        GameObject g = new GameObject("[Tutorial]", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvas = g.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 120;
        CanvasScaler cs = g.GetComponent<CanvasScaler>();
        cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        cs.referenceResolution = new Vector2(1920f, 1080f);
        cs.matchWidthOrHeight = 0.5f;
        g.transform.SetParent(transform, false);

        Image fondo = Imagen("Panel", canvas.transform, ArteExtra.Uno("Tema/panel_serio"), new Color(1f, 1f, 1f, 0.97f));
        if (fondo.sprite != null) { fondo.type = Image.Type.Sliced; fondo.pixelsPerUnitMultiplier = 0.25f; }
        else fondo.color = new Color(0.06f, 0.08f, 0.16f, 0.92f);
        panel = fondo.rectTransform;
        panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 1f);
        panel.pivot = new Vector2(0.5f, 1f);
        panel.anchoredPosition = new Vector2(0f, -86f);   // debajo de la franja del HUD
        panel.sizeDelta = new Vector2(1180f, 250f);

        textoPaso = Texto("Paso", panel, 24, new Color(1f, 0.83f, 0.3f), new Vector2(0f, -30f));
        textoInstruccion = Texto("Instruccion", panel, 42, Color.white, new Vector2(0f, -80f));
        textoPista = Texto("Pista", panel, 25, new Color(0.85f, 0.9f, 1f), new Vector2(0f, -132f));
        textoPista.horizontalOverflow = HorizontalWrapMode.Wrap;
        textoPista.rectTransform.sizeDelta = new Vector2(1080f, 70f);
        textoSeguir = Texto("Seguir", panel, 24, new Color(1f, 0.85f, 0.3f), new Vector2(0f, -222f));
        textoSeguir.enabled = false;
        textoProgreso = Texto("Progreso", panel, 30, new Color(0.5f, 1f, 0.6f), new Vector2(470f, -30f));
        textoProgreso.enabled = false;

        GameObject fila = new GameObject("Teclas", typeof(RectTransform));
        filaTeclas = (RectTransform)fila.transform;
        filaTeclas.SetParent(panel, false);
        filaTeclas.anchorMin = filaTeclas.anchorMax = new Vector2(0.5f, 1f);
        filaTeclas.anchoredPosition = new Vector2(0f, -215f);
        fila.SetActive(false);

        imgResaltado = Imagen("Resaltado", canvas.transform, ArteExtra.Uno("Efectos/aro_pisoton"), new Color(1f, 0.85f, 0.25f, 1f));
        if (imgResaltado.sprite == null) imgResaltado.sprite = Provisional.Circulo;
        imgResaltado.preserveAspect = true;
        resaltado = imgResaltado.rectTransform;
        resaltado.sizeDelta = new Vector2(300f, 300f);
        resaltado.gameObject.SetActive(false);

        // SALTAR: vuelve al menú (queda como visto).
        RectTransform raiz = (RectTransform)canvas.transform;
        Image saltar = Boton(raiz, "SALTAR TUTORIAL", Vector2.zero, new Color(0.45f, 0.48f, 0.6f, 0.9f), Saltar, 22, new Vector2(250f, 60f));
        saltar.rectTransform.anchorMin = saltar.rectTransform.anchorMax = new Vector2(0.5f, 1f);
        saltar.rectTransform.anchoredPosition = new Vector2(470f, -372f);
        botonSaltar = saltar.gameObject;
    }

    private void Mostrar(int paso, string instruccion, string pista, string[] teclas, Vector2? senalar)
    {
        panel.gameObject.SetActive(true);
        aparicion = Time.unscaledTime;
        textoPaso.text = "TUTORIAL  ·  PASO " + paso + " DE " + Pasos;
        textoInstruccion.text = instruccion;
        textoPista.text = pista;
        PonerTeclas(teclas);
        Resaltar(senalar);
        // Con teclas, el cartel crece un poco para la fila de teclas.
        panel.sizeDelta = new Vector2(1180f, teclas != null ? 300f : 250f);
        filaTeclas.anchoredPosition = new Vector2(0f, -218f);
        textoSeguir.rectTransform.anchoredPosition = new Vector2(0f, teclas != null ? -280f : -222f);
        if (botonSaltar != null) ((RectTransform)botonSaltar.transform).anchoredPosition = new Vector2(470f, teclas != null ? -422f : -372f);
        GestorAudio.Reproducir(Snd.PoderRecoger, 0.35f);
    }

    private void PonerTeclas(string[] teclas)
    {
        for (int i = filaTeclas.childCount - 1; i >= 0; i--) Destroy(filaTeclas.GetChild(i).gameObject);
        if (teclas == null || teclas.Length == 0) { filaTeclas.gameObject.SetActive(false); return; }
        filaTeclas.gameObject.SetActive(true);
        float x = 0f;
        List<RectTransform> hechas = new List<RectTransform>();
        foreach (string t in teclas)
        {
            if (t == "+")
            {
                Text mas = Texto("Mas", filaTeclas, 54, Color.white, Vector2.zero);
                mas.text = "+";
                mas.rectTransform.anchorMin = mas.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                mas.rectTransform.sizeDelta = new Vector2(50f, 70f);
                hechas.Add(mas.rectTransform);
                continue;
            }
            float ancho = t.Length > 1 ? 40f + t.Length * 26f : 82f;
            Image cara = Imagen("Tecla" + t, filaTeclas, spTecla, Color.white);
            if (spTecla == null) cara.color = new Color(0.92f, 0.93f, 0.97f);
            else { cara.type = Image.Type.Sliced; cara.pixelsPerUnitMultiplier = 0.5f; }
            cara.rectTransform.sizeDelta = new Vector2(ancho, 80f);
            Text letra = Texto("Letra", cara.rectTransform, t.Length > 1 ? 32 : 44, new Color(0.08f, 0.09f, 0.16f), new Vector2(0f, 10f));
            letra.rectTransform.anchorMin = letra.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            letra.text = t;
            letra.GetComponent<Outline>().effectColor = new Color(1f, 1f, 1f, 0.4f);
            letra.GetComponent<Outline>().effectDistance = new Vector2(1f, -1f);
            hechas.Add(cara.rectTransform);
        }
        // Centradas en fila.
        float total = 0f;
        foreach (RectTransform r in hechas) total += r.sizeDelta.x + 14f;
        total -= 14f;
        x = -total * 0.5f;
        foreach (RectTransform r in hechas)
        {
            r.anchoredPosition = new Vector2(x + r.sizeDelta.x * 0.5f, 0f);
            x += r.sizeDelta.x + 14f;
        }
    }

    private void Resaltar(Vector2? dondePantalla)
    {
        if (resaltado == null) return;
        if (dondePantalla == null || !tactil) { resaltado.gameObject.SetActive(false); return; }
        resaltado.gameObject.SetActive(true);
        resaltado.anchorMin = resaltado.anchorMax = dondePantalla.Value;
        resaltado.anchoredPosition = Vector2.zero;
    }

    private void MarcarProgreso(float k, string texto = null)
    {
        if (textoProgreso == null) return;
        textoProgreso.enabled = true;
        textoProgreso.text = texto ?? Mathf.RoundToInt(k * 100f) + "%";
    }

    private void OcultarProgreso() { if (textoProgreso != null) textoProgreso.enabled = false; }

    private void MostrarFinal()
    {
        if (botonSaltar != null) botonSaltar.SetActive(false);
        pantallaFinal = new GameObject("Completado", typeof(RectTransform));
        RectTransform rt = (RectTransform)pantallaFinal.transform;
        rt.SetParent(canvas.transform, false);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        Image velo = Imagen("Velo", rt, null, new Color(0f, 0f, 0f, 0.6f));
        velo.rectTransform.anchorMin = Vector2.zero;
        velo.rectTransform.anchorMax = Vector2.one;
        velo.rectTransform.offsetMin = velo.rectTransform.offsetMax = Vector2.zero;
        velo.raycastTarget = true;

        Text titulo = Texto("Titulo", rt, 96, new Color(1f, 0.85f, 0.25f), new Vector2(0f, 170f));
        titulo.rectTransform.anchorMin = titulo.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        titulo.text = "¡TUTORIAL COMPLETADO!";
        titulo.GetComponent<Outline>().effectDistance = new Vector2(5f, -5f);
        Text sub = Texto("Sub", rt, 32, Color.white, new Vector2(0f, 60f));
        sub.rectTransform.anchorMin = sub.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        sub.rectTransform.sizeDelta = new Vector2(1300f, 140f);
        sub.text = "MUÉVETE · REPARA · AGARRA PODERES · LEE LOS ?\nESQUIVA AL DEMOLEDOR · BLOQUÉALO · DESATA TU FURIA · ¡AL ASCENSOR!";

        Boton(rt, "JUGAR AHORA", new Vector2(-230f, -90f), new Color(0.3f, 0.85f, 0.45f), JugarAhora, 36, new Vector2(400f, 110f));
        Boton(rt, "VOLVER AL MENÚ", new Vector2(230f, -90f), new Color(0.35f, 0.6f, 1f), VolverAlMenu, 36, new Vector2(400f, 110f));
        GestorAudio.Reproducir(SndExtra.IraLista);
        Time.timeScale = 0f;
        JugadorCenital.EntradaBloqueada = true;
    }

    private Image Boton(RectTransform padre, string texto, Vector2 pos, Color color, UnityEngine.Events.UnityAction accion, int tamTexto, Vector2 tam)
    {
        Image img = Imagen(texto, padre, ArteExtra.Uno("Controles/boton"), color);
        img.rectTransform.anchorMin = img.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        img.rectTransform.anchoredPosition = pos;
        img.rectTransform.sizeDelta = tam;
        if (img.sprite != null) { img.type = Image.Type.Sliced; img.pixelsPerUnitMultiplier = 0.5f; }
        img.raycastTarget = true;
        Button b = img.gameObject.AddComponent<Button>();
        b.onClick.AddListener(accion);
        Text t = Texto("Texto", img.rectTransform, tamTexto, Color.white, Vector2.zero);
        t.rectTransform.anchorMin = t.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        t.rectTransform.sizeDelta = tam;
        t.text = texto;
        return img;
    }

    /// <summary>Del tutorial a la partida de verdad: la planta baja desde cero, con el mismo personaje.</summary>
    private void JugarAhora()
    {
        Time.timeScale = 1f;
        JugadorCenital.EntradaBloqueada = false;
        GameSession.SeleccionarNivel(true, 0);
        GameSession.Tutorial = false;
        NavegadorEscenas.Cargar(Escenas.ParaPiso(0));
    }

    private void Saltar()
    {
        PlayerPrefs.SetInt(ClaveVisto, 1);
        PlayerPrefs.Save();
        VolverAlMenu();
    }

    private void VolverAlMenu()
    {
        Time.timeScale = 1f;
        JugadorCenital.EntradaBloqueada = false;
        GameSession.Tutorial = false;
        NavegadorEscenas.Cargar(Escenas.MenuPrincipal);
    }

    private Image Imagen(string nombre, Transform padre, Sprite sprite, Color c)
    {
        Image img = new GameObject(nombre, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        img.transform.SetParent(padre, false);
        img.sprite = sprite;
        img.color = c;
        img.raycastTarget = false;
        return img;
    }

    private Text Texto(string nombre, Transform padre, int tam, Color c, Vector2 pos)
    {
        Text t = new GameObject(nombre, typeof(RectTransform), typeof(Text), typeof(Outline)).GetComponent<Text>();
        t.transform.SetParent(padre, false);
        t.font = fuente;
        t.fontSize = tam;
        t.color = c;
        t.supportRichText = true;
        t.alignment = TextAnchor.MiddleCenter;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        t.rectTransform.anchorMin = t.rectTransform.anchorMax = new Vector2(0.5f, 1f);
        t.rectTransform.anchoredPosition = pos;
        t.rectTransform.sizeDelta = new Vector2(1100f, 60f);
        Outline o = t.GetComponent<Outline>();
        o.effectColor = new Color(0.03f, 0.04f, 0.1f);
        o.effectDistance = new Vector2(3f, -3f);
        return t;
    }
}
