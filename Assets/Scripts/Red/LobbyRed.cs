using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using DemoledorUnifranz.Game;
using DemoledorUnifranz.UI.Menus;

/// <summary>
/// Menú MULTIJUGADOR (2 a 4 jugadores): CREAR PARTIDA (cuántos jugadores, el piso y la dificultad; luego espera a que la
/// sala se llene: 2/2, 3/3 o 4/4) o UNIRSE (lista de partidas de la red Wi-Fi con sus lugares, o la IP a mano).
/// Con la sala llena, todos eligen personaje a la vez (no se puede repetir: los de los compañeros quedan bloqueados) y,
/// cuando todos están listos, cuenta 3 y empieza el piso en todos los equipos. Si alguien se va antes, se vuelve a esperar.
/// </summary>
public class LobbyRed : MonoBehaviour
{
    private static LobbyRed abierto;

    private static readonly string[] NombresPisos =
    {
        "PLANTA BAJA", "PISO 1 · GASTRONOMÍA Y ENFERMERÍA", "PISO 2 · INFORMÁTICA", "PISO 3 · AULAS 300",
        "PISO 4 · AULAS 400", "PISO 5 · AULAS 500", "PISO 6 · TERRAZA Y BIBLIOTECA",
    };

    private enum Pantalla { Inicio, ElegirJugadores, ElegirPiso, Esperando, Unirse, EnSala, Eligiendo, Cuenta }
    private Pantalla pantalla;

    private KitSpritesArcade kit;
    private RectTransform contenido;
    private Text titulo, subtitulo, estado;
    private InputField campoIp;
    private RectTransform listaPartidas;
    private readonly List<GameObject> botonesPartidas = new List<GameObject>();
    private float proximoRefresco, finCuenta;
    private int cuentaMostrada;
    private int jugadoresElegidos = 2;
    private Text[] filasSala;
    private string pisoTexto = "";

    public static bool Abierto { get { return abierto != null; } }

    /// <summary>Abre el menú multijugador (desde el menú principal).</summary>
    public static void Mostrar()
    {
        if (abierto != null) return;
        Canvas canvas = FabricaUIArcade.CrearCanvas("LobbyMultijugador", 850);
        FabricaUIArcade.AsegurarEventSystem();
        abierto = canvas.gameObject.AddComponent<LobbyRed>();
        abierto.Construir();
    }

    /// <summary>La conexión se cortó antes de empezar a jugar: vuelve al inicio del lobby con el motivo.</summary>
    public static void AvisarDesconexion()
    {
        SelectorPersonaje.CerrarAbierto();
        if (abierto == null) return;
        abierto.IrA(Pantalla.Inicio);
        abierto.estado.text = string.IsNullOrEmpty(RedJuego.UltimoMensaje) ? "Se cortó la conexión." : RedJuego.UltimoMensaje;
        abierto.estado.color = new Color(1f, 0.45f, 0.4f);
    }

    /// <summary>
    /// Anfitrión: un invitado se fue de la sala antes de empezar. Se libera su lugar y, si ya estaban eligiendo personaje,
    /// todos vuelven a esperar a que la sala se llene otra vez.
    /// </summary>
    public static void JugadorSalio(int indice, string nombre)
    {
        if (abierto == null || !RedJuego.EsAnfitrion) return;
        abierto.Salio(nombre);
    }

    private void Salio(string nombre)
    {
        if (pantalla == Pantalla.Eligiendo)
        {
            SelectorPersonaje.CerrarAbierto();
            for (int i = 0; i < RedJuego.MaxJugadores; i++) RedJuego.PersonajesRed[i] = -1;
        }
        if (pantalla == Pantalla.Eligiendo || pantalla == Pantalla.Esperando) IrA(Pantalla.Esperando);
        EnviarSala();
        estado.text = (string.IsNullOrEmpty(nombre) ? "Un compañero" : nombre) + " salió de la sala. Esperando...";
        estado.color = new Color(1f, 0.6f, 0.4f);
    }

    private void OnEnable() { RedJuego.AlMensaje += AlMensaje; }
    private void OnDisable() { RedJuego.AlMensaje -= AlMensaje; }
    private void OnDestroy() { if (abierto == this) abierto = null; }

    // ------------------------------------------------------------ construcción
    private void Construir()
    {
        kit = KitSpritesArcade.Actual();
        Image velo = FabricaUIArcade.CrearImagen(transform, "Velo", null, new Color(0.02f, 0.03f, 0.08f, 0.92f), true);
        FabricaUIArcade.Estirar(velo.rectTransform);

        titulo = FabricaUIArcade.CrearTexto(transform, "Titulo", "MULTIJUGADOR", 72, PaletaArcade.Amarillo);
        FabricaUIArcade.Centrar(titulo.rectTransform, new Vector2(0f, 440f), new Vector2(1700f, 100f));
        subtitulo = FabricaUIArcade.CrearTexto(transform, "Subtitulo", "", 28, PaletaArcade.Crema, TextAnchor.MiddleCenter, 3f, 0f, true);
        FabricaUIArcade.Centrar(subtitulo.rectTransform, new Vector2(0f, 370f), new Vector2(1700f, 44f));
        estado = FabricaUIArcade.CrearTexto(transform, "Estado", "", 30, PaletaArcade.Amarillo, TextAnchor.MiddleCenter, 3f, 0f, true);
        FabricaUIArcade.Centrar(estado.rectTransform, new Vector2(0f, -400f), new Vector2(1700f, 90f));
        estado.horizontalOverflow = HorizontalWrapMode.Wrap;

        contenido = FabricaUIArcade.CrearObjeto("Contenido", transform);
        FabricaUIArcade.Estirar(contenido);
        IrA(Pantalla.Inicio);
    }

    private void Limpiar()
    {
        for (int i = contenido.childCount - 1; i >= 0; i--) Destroy(contenido.GetChild(i).gameObject);
        botonesPartidas.Clear();
        campoIp = null;
        listaPartidas = null;
    }

    private Button Boton(string texto, Sprite sprite, Vector2 pos, Vector2 tam, UnityEngine.Events.UnityAction accion, int fuente = 38, Sprite icono = null)
    {
        Button b = FabricaUIArcade.CrearBoton(contenido, "Boton_" + texto, texto, sprite, tam, fuente, icono, kit);
        FabricaUIArcade.Centrar((RectTransform)b.transform, pos, tam);
        b.onClick.AddListener(() => { GestorAudio.Reproducir(Snd.MenuConfirmar); accion(); });
        return b;
    }

    private void Seleccionar(Button b)
    {
        if (b != null && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(b.gameObject);
    }

    private void IrA(Pantalla p)
    {
        pantalla = p;
        Limpiar();
        filasSala = null;
        estado.color = PaletaArcade.Amarillo;
        switch (p)
        {
            case Pantalla.Inicio:
                titulo.text = "MULTIJUGADOR";
                subtitulo.text = "DE 2 A 4 JUGADORES EN LA MISMA RED WI-FI (O EN EL HOTSPOT DE UN CELULAR)";
                estado.text = "Uno crea la partida y los demás se unen. ¡Y llegan más demoledores!";
                Button crear = Boton("CREAR PARTIDA", kit.botonAmarillo, new Vector2(0f, 150f), new Vector2(640f, 110f), () => IrA(Pantalla.ElegirJugadores), 42, kit.iconoJugar);
                Button unirse = Boton("UNIRSE", kit.botonAzul, new Vector2(0f, 10f), new Vector2(640f, 110f), () => { RedJuego.Buscar(); IrA(Pantalla.Unirse); }, 42, kit.iconoArriba);
                Button volver = Boton("VOLVER", kit.botonRojo, new Vector2(0f, -140f), new Vector2(480f, 96f), Cerrar, 36, kit.iconoCasa);
                FabricaUIArcade.NavegacionVertical(crear, unirse, volver);
                Seleccionar(crear);
                break;

            case Pantalla.ElegirJugadores:
                titulo.text = "CREAR PARTIDA";
                subtitulo.text = "¿CUÁNTOS JUGADORES VAN A SER?";
                estado.text = "La partida empieza recién cuando estén todos.";
                {
                    List<Selectable> ops = new List<Selectable>();
                    for (int n = 2; n <= RedJuego.MaxJugadores; n++)
                    {
                        int k = n;
                        int dem = RedJuego.DemoledoresPara(n);
                        Sprite sp = n == 2 ? kit.botonAzul : n == 3 ? kit.botonMorado : kit.botonAmarillo;
                        Button b = Boton(n + " JUGADORES  ·  " + dem + " DEMOLEDORES", sp, new Vector2(0f, 200f - (n - 2) * 110f),
                            new Vector2(860f, 96f), () => { jugadoresElegidos = k; IrA(Pantalla.ElegirPiso); }, 36);
                        ops.Add(b);
                    }
                    Button atras = Boton("VOLVER", kit.botonRojo, new Vector2(0f, -160f), new Vector2(420f, 86f), () => IrA(Pantalla.Inicio), 32, kit.iconoCasa);
                    ops.Add(atras);
                    FabricaUIArcade.NavegacionVertical(ops.ToArray());
                    Seleccionar(ops[0] as Button);
                }
                break;

            case Pantalla.ElegirPiso:
                titulo.text = "CREAR PARTIDA  ·  " + jugadoresElegidos + " JUGADORES";
                subtitulo.text = "¿EN QUÉ PISO JUEGAN?";
                estado.text = "";
                List<Selectable> pisos = new List<Selectable>();
                for (int i = 0; i < NombresPisos.Length; i++)
                {
                    int k = i;
                    string escena = Escenas.ParaPiso(i);
                    if (!NavegadorEscenas.Disponible(escena)) continue;
                    Button b = Boton(NombresPisos[i], i % 2 == 0 ? kit.botonAzul : kit.botonMorado, new Vector2(0f, 290f - pisos.Count * 76f),
                        new Vector2(900f, 68f), () => ElegirDificultadY(k, false), 30);
                    pisos.Add(b);
                }
                // SUPERVIVENCIA: el escenario EL GRAN HALL con oleadas de villanos.
                if (NavegadorEscenas.Disponible(Escenas.ParaPiso(0)))
                    pisos.Add(Boton("SUPERVIVENCIA · EL GRAN HALL", kit.botonRojo, new Vector2(0f, 290f - pisos.Count * 76f), new Vector2(900f, 68f),
                        () => ElegirDificultadY(0, true), 30));
                Button atrasP = Boton("VOLVER", kit.botonRojo, new Vector2(0f, 290f - pisos.Count * 76f - 14f), new Vector2(420f, 72f), () => IrA(Pantalla.ElegirJugadores), 30, kit.iconoCasa);
                pisos.Add(atrasP);
                FabricaUIArcade.NavegacionVertical(pisos.ToArray());
                Seleccionar(pisos[0] as Button);
                break;

            case Pantalla.Esperando:   // anfitrión
            {
                titulo.text = "ESPERANDO JUGADORES";
                subtitulo.text = pisoTexto;
                Text ip = FabricaUIArcade.CrearTexto(contenido, "Ip", "TU IP:  " + RedJuego.IpLocal(), 54, PaletaArcade.Crema);
                FabricaUIArcade.Centrar(ip.rectTransform, new Vector2(0f, 250f), new Vector2(1600f, 80f));
                CrearFilasSala(new Vector2(0f, 150f));
                Text ayuda = FabricaUIArcade.CrearTexto(contenido, "Ayuda",
                    "Tus compañeros entran a MULTIJUGADOR → UNIRSE. Si no ven la partida, que escriban esta IP.\n" +
                    "En Windows, si aparece el aviso del Firewall, pulsa \"Permitir acceso\".", 24, PaletaArcade.Crema, TextAnchor.MiddleCenter, 3f, 0f, true);
                FabricaUIArcade.Centrar(ayuda.rectTransform, new Vector2(0f, -150f), new Vector2(1600f, 90f));
                ayuda.horizontalOverflow = HorizontalWrapMode.Wrap;
                Button cancelar = Boton("CANCELAR", kit.botonRojo, new Vector2(0f, -260f), new Vector2(460f, 90f), () => { RedJuego.Salir("El anfitrión cerró la partida."); IrA(Pantalla.Inicio); }, 34, kit.iconoCasa);
                Seleccionar(cancelar);
                estado.text = "La partida empieza cuando la sala esté llena.";
                RefrescarSala();
                break;
            }

            case Pantalla.EnSala:   // invitado
            {
                titulo.text = "EN LA SALA";
                subtitulo.text = pisoTexto;
                CrearFilasSala(new Vector2(0f, 200f));
                Button salir = Boton("SALIR", kit.botonRojo, new Vector2(0f, -220f), new Vector2(420f, 90f), () => { RedJuego.Salir("Un compañero salió de la sala."); IrA(Pantalla.Inicio); }, 34, kit.iconoCasa);
                Seleccionar(salir);
                estado.text = "Esperando a que se llene la sala...";
                RefrescarSala();
                break;
            }

            case Pantalla.Unirse:
                titulo.text = "UNIRSE A UNA PARTIDA";
                subtitulo.text = "PARTIDAS EN TU RED WI-FI";
                estado.text = "Buscando partidas...";
                listaPartidas = FabricaUIArcade.CrearObjeto("Lista", contenido);
                FabricaUIArcade.Centrar(listaPartidas, new Vector2(0f, 150f), new Vector2(1000f, 300f));
                CrearCampoIp();
                Button conectar = Boton("CONECTAR", kit.botonAmarillo, new Vector2(300f, -160f), new Vector2(380f, 90f), () => Unirse(campoIp != null ? campoIp.text : ""), 34, kit.iconoJugar);
                Button volver2 = Boton("VOLVER", kit.botonRojo, new Vector2(0f, -280f), new Vector2(420f, 86f), () => { RedJuego.DejarDeBuscar(); RedJuego.Salir(); IrA(Pantalla.Inicio); }, 32, kit.iconoCasa);
                FabricaUIArcade.NavegacionVertical(conectar, volver2);
                proximoRefresco = 0f;
                break;

            case Pantalla.Eligiendo:
                titulo.text = "¡SALA COMPLETA!";
                subtitulo.text = RedJuego.JugadoresPresentes + " JUGADORES  ·  " + pisoTexto;
                estado.text = "";
                break;

            case Pantalla.Cuenta:
                titulo.text = "¡A REPARAR JUNTOS!";
                subtitulo.text = pisoTexto;
                break;
        }
    }

    // ------------------------------------------------------------ sala (n de N)
    private void CrearFilasSala(Vector2 arriba)
    {
        filasSala = new Text[RedJuego.MaxJugadores];
        for (int i = 0; i < RedJuego.MaxJugadores; i++)
        {
            Text t = FabricaUIArcade.CrearTexto(contenido, "Jugador" + (i + 1), "", 40, PaletaArcade.Crema, TextAnchor.MiddleCenter, 3f, 0f, true);
            FabricaUIArcade.Centrar(t.rectTransform, arriba + new Vector2(0f, -i * 58f), new Vector2(1300f, 56f));
            filasSala[i] = t;
        }
    }

    private static readonly Color[] ColoresJugador =
    {
        new Color(1f, 0.85f, 0.25f), new Color(0.4f, 0.85f, 1f), new Color(0.5f, 1f, 0.55f), new Color(1f, 0.55f, 0.85f)
    };

    /// <summary>Color de cada jugador (1 amarillo, 2 celeste, 3 verde, 4 rosado): el mismo de su etiqueta en el juego.</summary>
    public static Color ColorJugador(int i) { return ColoresJugador[Mathf.Clamp(i, 0, ColoresJugador.Length - 1)]; }

    private void RefrescarSala()
    {
        int esperados = RedJuego.JugadoresEsperados;
        int presentes = RedJuego.JugadoresPresentes;
        if (pantalla == Pantalla.Esperando || pantalla == Pantalla.EnSala)
            titulo.text = (pantalla == Pantalla.Esperando ? "ESPERANDO JUGADORES  " : "EN LA SALA  ") + presentes + "/" + esperados;
        if (filasSala == null) return;
        for (int i = 0; i < filasSala.Length; i++)
        {
            Text t = filasSala[i];
            if (t == null) continue;
            if (i >= esperados) { t.text = ""; continue; }
            bool esta = RedJuego.Presente(i);
            string nombre = esta ? (string.IsNullOrEmpty(RedJuego.NombresJugadores[i]) ? "JUGADOR " + (i + 1) : RedJuego.NombresJugadores[i]) : "· esperando ·";
            string yo = (RedJuego.EsAnfitrion ? i == 0 : i == RedJuego.MiIndice) ? "  (TÚ)" : "";
            t.text = "JUGADOR " + (i + 1) + ":  " + nombre + yo;
            t.color = esta ? ColorJugador(i) : new Color(1f, 1f, 1f, 0.35f);
        }
    }

    /// <summary>Anfitrión: manda a todos cómo está la sala.</summary>
    private void EnviarSala()
    {
        RedJuego.Enviar(MsgRed.Sala, w =>
        {
            w.Write((byte)RedJuego.JugadoresEsperados);
            w.Write((byte)RedJuego.MascaraPresentes);
            for (int i = 0; i < RedJuego.MaxJugadores; i++) w.Write(RedJuego.NombresJugadores[i] ?? "");
        });
        RefrescarSala();
    }

    private void CrearCampoIp()
    {
        Text etiqueta = FabricaUIArcade.CrearTexto(contenido, "EtiquetaIp", "O ESCRIBE LA IP DEL ANFITRIÓN:", 28, PaletaArcade.Crema, TextAnchor.MiddleLeft, 3f, 0f, true);
        FabricaUIArcade.Centrar(etiqueta.rectTransform, new Vector2(-160f, -90f), new Vector2(900f, 40f));

        Image fondo = FabricaUIArcade.CrearImagen(contenido, "CampoIp", kit.panel, Color.white, true);
        fondo.type = Image.Type.Sliced;
        FabricaUIArcade.Centrar(fondo.rectTransform, new Vector2(-200f, -160f), new Vector2(560f, 86f));
        Text texto = FabricaUIArcade.CrearTexto(fondo.transform, "Texto", "", 40, PaletaArcade.Crema, TextAnchor.MiddleCenter, 2f, 0f, true);
        FabricaUIArcade.Estirar(texto.rectTransform);
        texto.supportRichText = false;
        Text marcador = FabricaUIArcade.CrearTexto(fondo.transform, "Marcador", "192.168.1.10", 40, new Color(1f, 1f, 1f, 0.3f), TextAnchor.MiddleCenter, 0f, 0f, true);
        FabricaUIArcade.Estirar(marcador.rectTransform);
        campoIp = fondo.gameObject.AddComponent<InputField>();
        campoIp.textComponent = texto;
        campoIp.placeholder = marcador;
        campoIp.characterLimit = 15;
        campoIp.contentType = InputField.ContentType.Standard;
        campoIp.characterValidation = InputField.CharacterValidation.None;
        campoIp.text = PlayerPrefs.GetString("red_ultima_ip", "");
        // En el celular: teclado con números y punto, y el cuadro de texto del teclado visible.
        campoIp.keyboardType = TouchScreenKeyboardType.NumbersAndPunctuation;
        campoIp.shouldHideMobileInput = false;
        campoIp.onEndEdit.AddListener(v =>
        {
            Keyboard k = Keyboard.current;
            bool enter = k != null && (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame);
            bool listo = campoIp != null && campoIp.touchScreenKeyboard != null && campoIp.touchScreenKeyboard.status == TouchScreenKeyboard.Status.Done;
            if ((enter || listo) && !string.IsNullOrEmpty(v) && v.Trim().Length >= 7) Unirse(v);
        });
    }

    // ------------------------------------------------------------ acciones
    /// <summary>Quien crea la partida elige la dificultad (vale para todos).</summary>
    private void ElegirDificultadY(int piso, bool supervivencia)
    {
        SelectorDificultad.Mostrar(() =>
        {
            RedJuego.SupervivenciaElegida = supervivencia;
            pisoTexto = (supervivencia ? "SUPERVIVENCIA · EL GRAN HALL" : NombresPisos[Mathf.Clamp(piso, 0, NombresPisos.Length - 1)]) + "  ·  " + Dificultad.NombreActual;
            Crear(piso);
        }, null, "La eligen todos los jugadores: tú la decides");
    }

    private void Crear(int piso)
    {
        if (!RedJuego.CrearPartida(piso, jugadoresElegidos))
        {
            IrA(Pantalla.Inicio);
            estado.text = RedJuego.UltimoMensaje;
            estado.color = new Color(1f, 0.45f, 0.4f);
            return;
        }
        IrA(Pantalla.Esperando);
    }

    private void Unirse(string ip)
    {
        ip = (ip ?? "").Trim();
        if (ip.Length < 7) { estado.text = "Escribe una IP como 192.168.1.10"; estado.color = new Color(1f, 0.45f, 0.4f); return; }
        PlayerPrefs.SetString("red_ultima_ip", ip);
        estado.text = "Conectando con " + ip + "...";
        estado.color = PaletaArcade.Amarillo;
        RedJuego.DejarDeBuscar();
        RedJuego.Unirse(ip);
    }

    private void Cerrar()
    {
        RedJuego.DejarDeBuscar();
        if (!RedJuego.EnPartida) RedJuego.Salir();
        SelectorPersonaje.CerrarAbierto();
        Destroy(gameObject);
    }

    // ------------------------------------------------------------ mensajes
    private void AlMensaje(byte tipo, BinaryReader r)
    {
        switch (tipo)
        {
            case MsgRed.Conectado:
                break;

            case MsgRed.Hola:   // anfitrión: entró un invitado
            {
                int quien = RedJuego.Remitente;
                string firma = r.ReadString();
                string nombre = r.ReadString();
                if (!firma.StartsWith("REPARALOFRANZ"))
                {
                    RedJuego.Expulsar(quien, "Versión distinta del juego.");
                    return;
                }
                if (pantalla != Pantalla.Esperando || RedJuego.JugadoresPresentes >= RedJuego.JugadoresEsperados)
                {
                    RedJuego.Expulsar(quien, "La partida ya está llena.");
                    return;
                }
                RedJuego.RegistrarInvitado(quien, nombre);
                RedJuego.EnviarA(quien, MsgRed.Bienvenida, w =>
                {
                    w.Write(RedJuego.NombresJugadores[0] ?? "ANFITRION");
                    w.Write(RedJuego.PisoElegido);
                    w.Write((byte)Temporada.Actual);   // el invitado se ambienta igual que quien creó la partida
                    w.Write((byte)quien);              // su número de jugador
                    w.Write((byte)RedJuego.JugadoresEsperados);
                    w.Write(pisoTexto ?? "");
                });
                GestorAudio.Reproducir(SndExtra.RedConectado);
                EnviarSala();
                estado.text = (string.IsNullOrEmpty(nombre) ? "Un compañero" : nombre) + " entró a la sala.";
                estado.color = PaletaArcade.Amarillo;
                if (RedJuego.JugadoresPresentes >= RedJuego.JugadoresEsperados)
                {
                    RedJuego.Enviar(MsgRed.EmpezarEleccion);
                    EmpezarSeleccion();
                }
                break;
            }

            case MsgRed.Bienvenida:   // invitado: entró a la sala
            {
                RedJuego.NombresJugadores[0] = r.ReadString();
                RedJuego.PisoElegido = r.ReadInt32();
                if (r.BaseStream.Position < r.BaseStream.Length) AdoptarTemporada((TemaTemporada)Mathf.Clamp(r.ReadByte(), 0, 2));
                if (r.BaseStream.Position < r.BaseStream.Length) RedJuego.FijarMiIndice(r.ReadByte());
                if (r.BaseStream.Position < r.BaseStream.Length) RedJuego.JugadoresEsperados = Mathf.Clamp(r.ReadByte(), 2, RedJuego.MaxJugadores);
                pisoTexto = r.BaseStream.Position < r.BaseStream.Length ? r.ReadString() : NombresPisos[Mathf.Clamp(RedJuego.PisoElegido, 0, NombresPisos.Length - 1)];
                GestorAudio.Reproducir(SndExtra.RedConectado);
                RedJuego.DejarDeBuscar();
                IrA(Pantalla.EnSala);
                break;
            }

            case MsgRed.Sala:   // invitado: cómo está la sala
            {
                RedJuego.JugadoresEsperados = Mathf.Clamp(r.ReadByte(), 2, RedJuego.MaxJugadores);
                RedJuego.MascaraPresentes = r.ReadByte() | 1;
                for (int i = 0; i < RedJuego.MaxJugadores; i++) RedJuego.NombresJugadores[i] = r.ReadString();
                if (pantalla == Pantalla.Eligiendo && RedJuego.JugadoresPresentes < RedJuego.JugadoresEsperados)
                {
                    // Alguien se fue mientras elegían: se vuelve a esperar.
                    SelectorPersonaje.CerrarAbierto();
                    for (int i = 0; i < RedJuego.MaxJugadores; i++) RedJuego.PersonajesRed[i] = -1;
                    IrA(Pantalla.EnSala);
                    estado.text = "Un compañero salió. Esperando a que se llene la sala otra vez...";
                    estado.color = new Color(1f, 0.6f, 0.4f);
                }
                RefrescarSala();
                break;
            }

            case MsgRed.EmpezarEleccion:   // invitado
                EmpezarSeleccion();
                break;

            case MsgRed.Elegir:   // anfitrión: un invitado eligió
            {
                int quien = RedJuego.Remitente;
                int idx = r.ReadInt32();
                if (idx < 0 || idx >= Personajes.Elegibles.Length || OcupadoPorOtro(idx, quien))
                {
                    RedJuego.EnviarA(quien, MsgRed.Rechazo, w => w.Write("¡Ese personaje ya lo eligió un compañero! Elige otro."));
                    return;
                }
                if (quien > 0 && quien < RedJuego.MaxJugadores) RedJuego.PersonajesRed[quien] = idx;
                EnviarSeleccion();
                break;
            }

            case MsgRed.Seleccion:   // invitado
                for (int i = 0; i < RedJuego.MaxJugadores; i++) RedJuego.PersonajesRed[i] = r.ReadInt32();
                ActualizarEstadoSeleccion();
                break;

            case MsgRed.Rechazo:   // invitado
                RedJuego.PersonajeInvitado = -1;
                SelectorPersonaje.Desbloquear(r.ReadString());
                break;

            case MsgRed.IniciarCuenta:   // invitado
                EmpezarCuenta();
                break;
        }
    }

    /// <summary>¿Algún otro jugador presente ya eligió ese personaje?</summary>
    private static bool OcupadoPorOtro(int idx, int yo)
    {
        for (int i = 0; i < RedJuego.MaxJugadores; i++)
            if (i != yo && RedJuego.Presente(i) && RedJuego.PersonajesRed[i] == idx) return true;
        return false;
    }

    /// <summary>
    /// Invitado: toma la ambientación de quien creó la partida (si el anfitrión está en Halloween y tú en Navidad, los dos
    /// ven Halloween), con un aviso si es distinta de la tuya. Al terminar la sesión vuelve la tuya.
    /// </summary>
    private static void AdoptarTemporada(TemaTemporada delAnfitrion)
    {
        TemaTemporada propia = Temporada.Actual;
        Temporada.FijarRemoto(delAnfitrion);
        if (propia != delAnfitrion)
            AvisoRed.Mostrar("AMBIENTACIÓN DE LA PARTIDA: " + Temporada.Nombre(delAnfitrion), 2.5f);
    }

    private void EmpezarSeleccion()
    {
        GestorAudio.Reproducir(SndExtra.RedConectado);
        RedJuego.DejarDeBuscar();
        IrA(Pantalla.Eligiendo);
        for (int i = 0; i < RedJuego.MaxJugadores; i++) RedJuego.PersonajesRed[i] = -1;
        int yo = RedJuego.EsAnfitrion ? 0 : RedJuego.MiIndice;
        SelectorPersonaje.Ocupado = i => OcupadoPorOtro(i, yo);
        SelectorPersonaje.Estado = "";
        SelectorPersonaje.MostrarMulti(AlElegirPropio, () =>
        {
            RedJuego.Salir("Un compañero salió de la elección de personajes.");
            IrA(Pantalla.Inicio);
        });
        ActualizarEstadoSeleccion();
    }

    private void AlElegirPropio(int idx)
    {
        if (RedJuego.EsAnfitrion)
        {
            if (OcupadoPorOtro(idx, 0)) { SelectorPersonaje.Desbloquear("¡Ese ya lo eligió un compañero! Elige otro."); return; }
            RedJuego.PersonajeAnfitrion = idx;
            EnviarSeleccion();
        }
        else
        {
            RedJuego.Enviar(MsgRed.Elegir, w => w.Write(idx));
        }
    }

    private void EnviarSeleccion()
    {
        RedJuego.Enviar(MsgRed.Seleccion, w => { for (int i = 0; i < RedJuego.MaxJugadores; i++) w.Write(RedJuego.PersonajesRed[i]); });
        ActualizarEstadoSeleccion();
        // ¿Todos los presentes eligieron (y la sala está llena)?
        int listos = 0, presentes = 0;
        for (int i = 0; i < RedJuego.MaxJugadores; i++)
        {
            if (!RedJuego.Presente(i)) continue;
            presentes++;
            if (RedJuego.PersonajesRed[i] >= 0) listos++;
        }
        if (presentes >= RedJuego.JugadoresEsperados && listos == presentes)
        {
            RedJuego.Enviar(MsgRed.IniciarCuenta);
            EmpezarCuenta();
        }
    }

    private void ActualizarEstadoSeleccion()
    {
        int yo = RedJuego.EsAnfitrion ? 0 : RedJuego.MiIndice;
        int listos = 0, presentes = 0;
        System.Text.StringBuilder s = new System.Text.StringBuilder();
        for (int i = 0; i < RedJuego.MaxJugadores; i++)
        {
            if (!RedJuego.Presente(i)) continue;
            presentes++;
            int p = RedJuego.PersonajesRed[i];
            if (p >= 0) listos++;
            if (i == yo || p < 0 || p >= Personajes.Elegibles.Length) continue;
            if (s.Length > 0) s.Append("  ·  ");
            s.Append("J").Append(i + 1).Append(": ").Append(Personajes.Elegibles[p].nombre.ToUpperInvariant());
        }
        bool propioListo = RedJuego.PersonajesRed[Mathf.Clamp(yo, 0, RedJuego.MaxJugadores - 1)] >= 0;
        string cabeza = "LISTOS " + listos + "/" + presentes;
        if (propioListo && listos < presentes) cabeza = "¡LISTO! ESPERANDO A LOS DEMÁS (" + listos + "/" + presentes + ")";
        SelectorPersonaje.Estado = s.Length > 0 ? cabeza + "  —  " + s : cabeza;
    }

    private void EmpezarCuenta()
    {
        RedJuego.MarcarPartidaIniciada();
        SelectorPersonaje.CerrarAbierto();
        IrA(Pantalla.Cuenta);
        finCuenta = Time.unscaledTime + 3f;
        cuentaMostrada = -1;
    }

    private void Update()
    {
        if (pantalla == Pantalla.Unirse) RefrescarLista();
        // En el celular el teclado tapa la mitad de abajo: mientras se escribe la IP todo sube y se ve lo que escribes.
        if (contenido != null)
        {
            float alto = Application.isMobilePlatform && campoIp != null && campoIp.isFocused ? 430f : 0f;
            Vector2 pc = contenido.anchoredPosition;
            if (Mathf.Abs(pc.y - alto) > 0.5f)
                contenido.anchoredPosition = new Vector2(pc.x, Mathf.Lerp(pc.y, alto, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime)));
            else if (pc.y != alto) contenido.anchoredPosition = new Vector2(pc.x, alto);
        }
        if ((pantalla == Pantalla.Esperando || pantalla == Pantalla.EnSala) && !string.IsNullOrEmpty(RedJuego.UltimoMensaje) && RedJuego.Rol == RolRed.Ninguno)
        {
            IrA(Pantalla.Inicio);
            estado.text = RedJuego.UltimoMensaje;
            estado.color = new Color(1f, 0.45f, 0.4f);
        }

        if (pantalla == Pantalla.Cuenta)
        {
            int resto = Mathf.CeilToInt(finCuenta - Time.unscaledTime);
            if (resto != cuentaMostrada)
            {
                cuentaMostrada = resto;
                if (resto > 0)
                {
                    estado.text = "EMPIEZA EN " + resto + "...";
                    GestorAudio.Reproducir(Snd.MenuMover);
                }
            }
            if (resto <= 0 && RedJuego.EsAnfitrion)
            {
                pantalla = Pantalla.Inicio;   // una sola vez
                estado.text = "¡VAMOS!";
                GameSession.SeleccionarNivel(true, RedJuego.PisoElegido);
                GameSession.Supervivencia = RedJuego.SupervivenciaElegida;
                string escena = Escenas.ParaPiso(RedJuego.PisoElegido);
                Destroy(gameObject, 0.5f);
                if (!NavegadorEscenas.Cargar(escena)) UnityEngine.SceneManagement.SceneManager.LoadScene(escena);
            }
            else if (resto <= 0) estado.text = "CARGANDO EL PISO...";
        }

        Keyboard k = Keyboard.current;
        if (k != null && k.escapeKey.wasPressedThisFrame && !SelectorPersonaje.Abierto && !SelectorDificultad.Abierto && pantalla != Pantalla.Cuenta)
        {
            if (pantalla == Pantalla.Inicio) Cerrar();
            else if (pantalla == Pantalla.ElegirPiso) IrA(Pantalla.ElegirJugadores);
            else if (pantalla == Pantalla.ElegirJugadores) IrA(Pantalla.Inicio);
            else { RedJuego.Salir(); IrA(Pantalla.Inicio); }
        }
    }

    private string firmaListaAnterior = "";

    private void RefrescarLista()
    {
        if (listaPartidas == null || Time.unscaledTime < proximoRefresco) return;
        proximoRefresco = Time.unscaledTime + 0.5f;
        if (RedJuego.Rol == RolRed.Ninguno) RedJuego.Buscar();   // tras un intento fallido sigue buscando
        // Los botones solo se rehacen si cambió la lista (antes se rehacían cada medio segundo y en el celular
        // el toque se perdía porque el botón desaparecía mientras lo apretabas).
        System.Text.StringBuilder firma = new System.Text.StringBuilder();
        foreach (RedJuego.PartidaEncontrada p in RedJuego.Encontradas.Values)
            if (Time.unscaledTime - p.vista <= 6f) firma.Append(p.ip).Append('|').Append(p.nombre).Append('|').Append(p.piso).Append('|').Append(p.enSala).Append('/').Append(p.esperados).Append(';');
        string firmaLista = firma.ToString();
        bool igual = firmaLista == firmaListaAnterior && botonesPartidas.Count > 0;
        firmaListaAnterior = firmaLista;
        int n = igual ? botonesPartidas.Count : 0;
        if (!igual)
        {
            foreach (GameObject g in botonesPartidas) if (g != null) Destroy(g);
            botonesPartidas.Clear();
        }
        foreach (RedJuego.PartidaEncontrada p in RedJuego.Encontradas.Values)
        {
            if (igual) break;
            if (Time.unscaledTime - p.vista > 6f) continue;
            string ip = p.ip;
            string texto = p.nombre + "  ·  " + NombresPisos[Mathf.Clamp(p.piso, 0, NombresPisos.Length - 1)] + "  ·  " + p.enSala + "/" + p.esperados;
            Button b = FabricaUIArcade.CrearBoton(listaPartidas, "Partida_" + ip, texto, kit.botonAzul, new Vector2(1000f, 80f), 28, kit.iconoJugar, kit);
            FabricaUIArcade.Centrar((RectTransform)b.transform, new Vector2(0f, 110f - n * 92f), new Vector2(1000f, 80f));
            b.onClick.AddListener(() => Unirse(ip));
            botonesPartidas.Add(b.gameObject);
            if (++n >= 3) break;
        }
        if (RedJuego.Rol == RolRed.Invitado && !RedJuego.Conectado) return;   // conectando: deja el mensaje
        if (!string.IsNullOrEmpty(RedJuego.UltimoMensaje) && RedJuego.Rol == RolRed.Ninguno)
        {
            estado.text = RedJuego.UltimoMensaje;
            estado.color = new Color(1f, 0.45f, 0.4f);
        }
        else estado.text = n == 0 ? "Buscando partidas... (también puedes escribir la IP)" : "Elige la partida a la que quieres entrar.";
    }
}
