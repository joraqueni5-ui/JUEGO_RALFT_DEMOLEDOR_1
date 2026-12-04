using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;
using UnityEngine.SceneManagement;
using DemoledorUnifranz.Game;
using DemoledorUnifranz.UI.Menus;

public enum RolRed { Ninguno, Anfitrion, Invitado }

/// <summary>Tipos de mensaje de la red (el primer byte de cada paquete).</summary>
public static class MsgRed
{
    public const byte Hola = 1, Bienvenida = 2, Elegir = 3, Seleccion = 4, Cargar = 5, ListoEscena = 6, Mundo = 7,
        SpriteDef = 8, PedirSprite = 9, SpritePng = 10, Entrada = 11, Evento = 12, Adios = 14, Ping = 15, Rechazo = 16,
        IniciarCuenta = 17,
        /// <summary>Anfitrión → todos: cuántos hay en la sala (n de N) y sus nombres.</summary>
        Sala = 18,
        /// <summary>Anfitrión → todos: la sala se llenó, a elegir personaje.</summary>
        EmpezarEleccion = 19;
    // Internos (no viajan por la red): los genera el propio equipo en el hilo principal.
    public const byte Conectado = 200, Desconectado = 201;
}

/// <summary>Subtipos de MsgRed.Evento.</summary>
public static class EvRed
{
    public const byte Sonido = 1, Temblor = 2, AvisoUlti = 3, OcultarUlti = 4, DatoUtil = 5, Bucle = 6, Clip = 7, Secuencia = 8;
}

/// <summary>
/// MULTIJUGADOR POR WI-FI (o el hotspot de un celular), de 2 a 4 jugadores. Sin paquetes externos: TCP para el juego y UDP
/// para encontrar partidas en la red. Un equipo es el ANFITRIÓN (simula todo: demoledores, mini villanos, objetos, puntos)
/// y los demás son INVITADOS (mandan su movimiento y sus martillazos y dibujan lo que les manda el anfitrión).
/// El anfitrión es el jugador 0 y los invitados el 1, 2 y 3 (en el orden en que entran). El anfitrión elige al crear la
/// partida cuántos serán (2, 3 o 4) y nadie empieza a elegir personaje hasta que la sala esté llena.
/// Este objeto vive entre escenas mientras haya una sesión. La interfaz está en LobbyRed y el juego en EspejoRed.
/// </summary>
public class RedJuego : MonoBehaviour
{
    public const int PuertoJuego = 47811;
    public const int PuertoDescubrir = 47812;
    /// <summary>El anfitrión escucha aquí las preguntas "¿hay partida?" del invitado y le contesta directo a él
    /// (sirve aunque el celular o el punto de acceso Wi-Fi bloqueen la difusión, que es lo que pasa en Android).</summary>
    public const int PuertoSondeo = 47813;
    public const int MaxJugadores = 4;
    private const string Firma = "REPARALOFRANZ1";

    private static RedJuego inst;

    // ------------------------------------------------------------ estado público
    public static RolRed Rol { get; private set; }
    /// <summary>Anfitrión: hay al menos un invitado conectado. Invitado: está conectado con el anfitrión.</summary>
    public static bool Conectado { get { return inst != null && inst.HayConexion(); } }
    public static bool EsAnfitrion { get { return Rol == RolRed.Anfitrion; } }
    public static bool EsInvitado { get { return Rol == RolRed.Invitado; } }
    /// <summary>Hay una sesión multijugador en curso (conectados y la partida empezó).</summary>
    public static bool EnPartida { get { return Rol != RolRed.Ninguno && Conectado && partidaIniciada; } }
    public static bool EsInvitadoEnPartida { get { return EsInvitado && EnPartida; } }
    public static bool EsAnfitrionEnPartida { get { return EsAnfitrion && EnPartida; } }

    /// <summary>Cuántos jugadores tendrá la partida (2, 3 o 4): lo elige el anfitrión.</summary>
    public static int JugadoresEsperados = 2;
    /// <summary>Número de este jugador: 0 el anfitrión, 1 a 3 los invitados.</summary>
    public static int MiIndice { get; private set; }
    /// <summary>Quién mandó el mensaje que se está procesando (dentro de AlMensaje).</summary>
    public static int Remitente { get; private set; }
    /// <summary>Si es 0 o más, Enviar solo le manda a ese jugador (para respuestas puntuales del anfitrión).</summary>
    public static int Destino = -1;

    /// <summary>Personaje de cada jugador (índices en Personajes.Elegibles; -1 = todavía no eligió).</summary>
    public static readonly int[] PersonajesRed = { -1, -1, -1, -1 };
    /// <summary>Nombre del equipo de cada jugador de la sala ("" = lugar libre).</summary>
    public static readonly string[] NombresJugadores = { "", "", "", "" };
    /// <summary>Jugadores presentes (bit i = el jugador i está). Lo lleva el anfitrión y lo manda a todos.</summary>
    public static int MascaraPresentes = 1;

    public static int PersonajeAnfitrion { get { return PersonajesRed[0]; } set { PersonajesRed[0] = value; } }
    /// <summary>El personaje de ESTE invitado (en el anfitrión, el del jugador 1).</summary>
    public static int PersonajeInvitado
    {
        get { return PersonajesRed[EsInvitado ? Mathf.Clamp(MiIndice, 1, 3) : 1]; }
        set { PersonajesRed[EsInvitado ? Mathf.Clamp(MiIndice, 1, 3) : 1] = value; }
    }

    public static int PisoElegido;
    /// <summary>El anfitrión eligió SUPERVIVENCIA (se juega en la escena de la planta baja con el escenario EL GRAN HALL).</summary>
    public static bool SupervivenciaElegida;
    private static bool partidaIniciada;

    /// <summary>Último problema de conexión (para mostrarlo en el menú).</summary>
    public static string UltimoMensaje = "";

    /// <summary>Llega un mensaje (en el hilo principal). El lector está colocado después del tipo; RedJuego.Remitente dice de quién.</summary>
    public static event Action<byte, BinaryReader> AlMensaje;

    /// <summary>¿El jugador 'i' está en la partida? (el 0 siempre).</summary>
    public static bool Presente(int i) { return i == 0 || (i > 0 && i < MaxJugadores && (MascaraPresentes & (1 << i)) != 0); }
    /// <summary>Cuántos jugadores hay ahora en la sala o en la partida.</summary>
    public static int JugadoresPresentes
    {
        get { int n = 0; for (int i = 0; i < MaxJugadores; i++) if (Presente(i)) n++; return n; }
    }
    /// <summary>Cantidad de demoledores según los jugadores: 2 jugadores → 2, 3 → 2, 4 → 3 (para no recargar el mapa).</summary>
    public static int DemoledoresPara(int jugadores) { return jugadores >= 4 ? 3 : jugadores >= 2 ? 2 : 1; }

    // ------------------------------------------------------------ interno
    private class Conexion
    {
        public int indice;
        public TcpClient cliente;
        public NetworkStream flujo;
        public readonly object candado = new object();
        public volatile bool viva;
        public float ultimoRecibido;
    }

    private struct Entrante
    {
        public int de;
        public byte[] datos;
    }

    private TcpListener oyente;
    private readonly List<Conexion> conexiones = new List<Conexion>();
    private readonly object candadoLista = new object();
    private Thread hiloAceptar, hiloBuscar, hiloSondeo, hiloPreguntar;
    private UdpClient udpAnuncio, udpBuscar, udpSondeo;
    private readonly ConcurrentQueue<Entrante> entrantes = new ConcurrentQueue<Entrante>();
    private volatile bool cerrando;
    private volatile int invitadosVivos;
    private float proximoAnuncio, proximoPing;
    private string nombrePartida = "PARTIDA";
#if UNITY_ANDROID && !UNITY_EDITOR
    private AndroidJavaObject bloqueoMulticast;
#endif

    /// <summary>Partidas encontradas en la red: IP → (nombre, piso, jugadores, última vez vista).</summary>
    public static readonly Dictionary<string, PartidaEncontrada> Encontradas = new Dictionary<string, PartidaEncontrada>();
    public class PartidaEncontrada { public string ip, nombre; public int piso, enSala = 1, esperados = 2; public float vista; }
    private readonly ConcurrentQueue<PartidaEncontrada> encontradasHilo = new ConcurrentQueue<PartidaEncontrada>();

    private bool HayConexion()
    {
        lock (candadoLista)
        {
            for (int i = 0; i < conexiones.Count; i++) if (conexiones[i].viva) return true;
        }
        return false;
    }

    private Conexion ConexionDe(int indice)
    {
        lock (candadoLista)
        {
            for (int i = 0; i < conexiones.Count; i++) if (conexiones[i].indice == indice) return conexiones[i];
        }
        return null;
    }

    private static RedJuego Asegurar()
    {
        if (inst != null) return inst;
        GameObject g = new GameObject("[RedJuego]");
        DontDestroyOnLoad(g);
        inst = g.AddComponent<RedJuego>();
        return inst;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ReiniciarEstatico()
    {
        inst = null;
        Rol = RolRed.Ninguno;
        partidaIniciada = false;
        LimpiarSala();
        AlMensaje = null;
        Encontradas.Clear();
    }

    private static void LimpiarSala()
    {
        for (int i = 0; i < MaxJugadores; i++) { PersonajesRed[i] = -1; NombresJugadores[i] = ""; }
        MascaraPresentes = 1;
        MiIndice = 0;
        Destino = -1;
    }

    // ------------------------------------------------------------ anfitrión
    /// <summary>Abre la partida para 'jugadores' (2 a 4): espera a los invitados y la anuncia en la red Wi-Fi.</summary>
    public static bool CrearPartida(int piso, int jugadores = 2)
    {
        RedJuego r = Asegurar();
        r.Cerrar(false);
        UltimoMensaje = "";
        Rol = RolRed.Anfitrion;
        PisoElegido = piso;
        JugadoresEsperados = Mathf.Clamp(jugadores, 2, MaxJugadores);
        LimpiarSala();
        partidaIniciada = false;
        r.nombrePartida = (SystemInfo.deviceName ?? "PARTIDA").ToUpperInvariant();
        NombresJugadores[0] = r.nombrePartida;
        try
        {
            r.oyente = new TcpListener(IPAddress.Any, PuertoJuego);
            r.oyente.Start(MaxJugadores);
        }
        catch (Exception e)
        {
            UltimoMensaje = "No se pudo abrir la partida (puerto " + PuertoJuego + " ocupado?): " + e.Message;
            Debug.LogWarning("[Red] " + UltimoMensaje);
            Rol = RolRed.Ninguno;
            return false;
        }
        r.cerrando = false;
        r.hiloAceptar = new Thread(r.Aceptar) { IsBackground = true, Name = "RedAceptar" };
        r.hiloAceptar.Start();
        try
        {
            r.udpAnuncio = new UdpClient();
            r.udpAnuncio.EnableBroadcast = true;
        }
        catch (Exception e) { Debug.LogWarning("[Red] Sin anuncio UDP: " + e.Message); }
        try
        {
            r.udpSondeo = new UdpClient();
            r.udpSondeo.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            r.udpSondeo.Client.Bind(new IPEndPoint(IPAddress.Any, PuertoSondeo));
            r.udpSondeo.EnableBroadcast = true;
            r.hiloSondeo = new Thread(r.ContestarSondeos) { IsBackground = true, Name = "RedSondeo" };
            r.hiloSondeo.Start();
        }
        catch (Exception e) { Debug.LogWarning("[Red] Sin sondeo UDP: " + e.Message); r.udpSondeo = null; }
        Debug.Log("[Red] Partida creada para " + JugadoresEsperados + ". IP: " + IpLocal() + " puerto " + PuertoJuego);
        return true;
    }

    /// <summary>La sala todavía tiene lugar (y la partida no empezó).</summary>
    private bool HayLugar { get { return !partidaIniciada && invitadosVivos < JugadoresEsperados - 1; } }

    /// <summary>Anfitrión: alguien preguntó "¿hay partida?": se le contesta directo con el anuncio.</summary>
    private void ContestarSondeos()
    {
        UdpClient u = udpSondeo;
        while (u != null && udpSondeo == u)
        {
            try
            {
                IPEndPoint desde = new IPEndPoint(IPAddress.Any, 0);
                byte[] datos = u.Receive(ref desde);
                if (!HayLugar || Rol != RolRed.Anfitrion) continue;
                string t = Encoding.UTF8.GetString(datos);
                if (!t.StartsWith(Firma + "|BUSCO")) continue;
                byte[] anuncio = DatosAnuncio();
                u.Send(anuncio, anuncio.Length, new IPEndPoint(desde.Address, PuertoDescubrir));
            }
            catch { if (udpSondeo != u) return; Thread.Sleep(100); }
        }
    }

    /// <summary>Anfitrión: acepta invitados mientras haya lugar. A cada uno le toca el primer número libre (1 a 3).</summary>
    private void Aceptar()
    {
        TcpListener o = oyente;
        while (!cerrando && o != null && oyente == o)
        {
            TcpClient c;
            try { c = o.AcceptTcpClient(); }
            catch (Exception e)
            {
                if (!cerrando && oyente == o) Debug.LogWarning("[Red] Aceptar: " + e.Message);
                return;
            }
            if (cerrando) { try { c.Close(); } catch { } return; }
            try
            {
                PrepararSocket(c);
                Conexion con = null;
                lock (candadoLista)
                {
                    if (HayLugar)
                    {
                        int libre = -1;
                        for (int i = 1; i < MaxJugadores && libre < 0; i++)
                        {
                            bool usado = false;
                            foreach (Conexion x in conexiones) if (x.indice == i && x.viva) usado = true;
                            if (!usado) libre = i;
                        }
                        if (libre > 0)
                        {
                            conexiones.RemoveAll(x => x.indice == libre);
                            con = new Conexion { indice = libre, cliente = c, flujo = c.GetStream(), viva = true };
                            conexiones.Add(con);
                            invitadosVivos++;
                        }
                    }
                }
                if (con == null)
                {
                    // Sala llena (o ya empezaron): se le avisa y se corta.
                    EnviarCrudo(c.GetStream(), MsgRed.Adios, w => w.Write("La partida ya está llena."));
                    try { c.Close(); } catch { }
                    continue;
                }
                entrantes.Enqueue(new Entrante { de = con.indice, datos = new[] { MsgRed.Conectado } });
                Conexion leer = con;
                new Thread(() => Leer(leer)) { IsBackground = true, Name = "RedLeer" + con.indice }.Start();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Red] Aceptar invitado: " + e.Message);
                try { c.Close(); } catch { }
            }
        }
    }

    // ------------------------------------------------------------ invitado
    /// <summary>Escucha los anuncios de partidas en la red (se ven en Encontradas).</summary>
    public static void Buscar()
    {
        RedJuego r = Asegurar();
        if (r.udpBuscar != null) return;
        r.AdquirirMulticastAndroid();
        try
        {
            r.udpBuscar = new UdpClient();
            r.udpBuscar.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            r.udpBuscar.Client.Bind(new IPEndPoint(IPAddress.Any, PuertoDescubrir));
            r.udpBuscar.EnableBroadcast = true;
            r.hiloBuscar = new Thread(r.EscucharAnuncios) { IsBackground = true, Name = "RedBuscar" };
            r.hiloBuscar.Start();
            r.hiloPreguntar = new Thread(r.Preguntar) { IsBackground = true, Name = "RedPreguntar" };
            r.hiloPreguntar.Start();
        }
        catch (Exception e)
        {
            UltimoMensaje = "No se puede buscar partidas: " + e.Message + ". Escribe la IP del anfitrión.";
            Debug.LogWarning("[Red] " + UltimoMensaje);
            r.udpBuscar = null;
        }
    }

    public static void DejarDeBuscar()
    {
        if (inst == null) return;
        try { if (inst.udpBuscar != null) inst.udpBuscar.Close(); } catch { }
        inst.udpBuscar = null;
        inst.LiberarMulticastAndroid();
    }

    /// <summary>
    /// Invitado: cada 1,5 s pregunta "¿hay partida?" a todas las direcciones de su red Wi-Fi (x.x.x.1 a x.x.x.254) y a las
    /// típicas de los puntos de acceso de celulares. El anfitrión contesta directo: así aparece en la lista aunque la red no
    /// deje pasar la difusión (lo normal cuando un celular comparte internet).
    /// </summary>
    private void Preguntar()
    {
        UdpClient u = udpBuscar;
        byte[] pregunta = Encoding.UTF8.GetBytes(Firma + "|BUSCO");
        string[] puntosDeAcceso = { "192.168.43.1", "192.168.49.1", "192.168.137.1", "172.20.10.1", "192.168.0.1", "192.168.1.1" };
        while (u != null && udpBuscar == u)
        {
            try
            {
                HashSet<string> enviados = new HashSet<string>();
                Action<string> enviar = dir =>
                {
                    if (!enviados.Add(dir)) return;
                    try { u.Send(pregunta, pregunta.Length, new IPEndPoint(IPAddress.Parse(dir), PuertoSondeo)); } catch { }
                };
                enviar("255.255.255.255");
                foreach (string pa in puntosDeAcceso) enviar(pa);
                foreach (IPAddress propia in IpsLocales())
                {
                    byte[] b = propia.GetAddressBytes();
                    string red = b[0] + "." + b[1] + "." + b[2] + ".";
                    enviar(red + "255");
                    for (int i = 1; i <= 254; i++)
                    {
                        if (i == b[3]) continue;
                        enviar(red + i);
                        if (i % 64 == 0) Thread.Sleep(5);   // sin ahogar la red
                    }
                }
            }
            catch { }
            for (int k = 0; k < 15 && udpBuscar == u; k++) Thread.Sleep(100);
        }
    }

    /// <summary>Las IPv4 de este equipo en redes locales (Wi-Fi, punto de acceso, cable). Sin datos móviles ni VPN.</summary>
    private static List<IPAddress> IpsLocales()
    {
        List<IPAddress> l = new List<IPAddress>();
        try
        {
            foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                string nombre = (ni.Name ?? "").ToLowerInvariant();
                if (nombre.StartsWith("rmnet") || nombre.StartsWith("ccmni") || nombre.StartsWith("pdp") || nombre.StartsWith("radio") ||
                    nombre.StartsWith("tun") || nombre.StartsWith("dummy") || nombre.Contains("vpn")) continue;
                foreach (UnicastIPAddressInformation u in ni.GetIPProperties().UnicastAddresses)
                {
                    if (u.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                    if (!EsPrivada(u.Address)) continue;
                    if (!l.Contains(u.Address)) l.Add(u.Address);
                }
            }
        }
        catch { }
        if (l.Count == 0)
        {
            IPAddress a;
            if (IPAddress.TryParse(IpLocal(), out a) && a.AddressFamily == AddressFamily.InterNetwork && EsPrivada(a)) l.Add(a);
        }
        return l;
    }

    private static bool EsPrivada(IPAddress a)
    {
        byte[] b = a.GetAddressBytes();
        if (b.Length != 4) return false;
        return b[0] == 10 || (b[0] == 172 && b[1] >= 16 && b[1] <= 31) || (b[0] == 192 && b[1] == 168);
    }

    private void EscucharAnuncios()
    {
        UdpClient u = udpBuscar;
        while (u != null && udpBuscar == u)
        {
            try
            {
                IPEndPoint desde = new IPEndPoint(IPAddress.Any, 0);
                byte[] datos = u.Receive(ref desde);
                string t = Encoding.UTF8.GetString(datos);
                string[] p = t.Split('|');
                if (p.Length < 3 || p[0] != Firma) continue;
                int piso; int.TryParse(p[2], out piso);
                int enSala = 1, esperados = 2;
                if (p.Length >= 5) { int.TryParse(p[3], out enSala); int.TryParse(p[4], out esperados); }
                encontradasHilo.Enqueue(new PartidaEncontrada { ip = desde.Address.ToString(), nombre = p[1], piso = piso, enSala = enSala, esperados = esperados });
            }
            catch { if (udpBuscar != u) return; Thread.Sleep(200); }
        }
    }

    /// <summary>Se conecta al anfitrión (en segundo plano). El resultado llega como MsgRed.Conectado o un UltimoMensaje.</summary>
    public static void Unirse(string ip)
    {
        RedJuego r = Asegurar();
        r.Cerrar(false);
        UltimoMensaje = "";
        Rol = RolRed.Invitado;
        partidaIniciada = false;
        LimpiarSala();
        r.cerrando = false;
        string destino = (ip ?? "").Trim();
        Thread t = new Thread(() => r.Conectar(destino)) { IsBackground = true, Name = "RedConectar" };
        t.Start();
    }

    private void Conectar(string ip)
    {
        try
        {
            TcpClient c = new TcpClient();
            IAsyncResult ar = c.BeginConnect(ip, PuertoJuego, null, null);
            if (!ar.AsyncWaitHandle.WaitOne(TimeSpan.FromSeconds(5)))
            {
                c.Close();
                UltimoMensaje = "No respondió " + ip + ". ¿Están en la misma red Wi-Fi?";
                entrantes.Enqueue(new Entrante { de = 0, datos = new[] { MsgRed.Desconectado } });
                return;
            }
            c.EndConnect(ar);
            PrepararSocket(c);
            Conexion con = new Conexion { indice = 0, cliente = c, flujo = c.GetStream(), viva = true };
            lock (candadoLista) { conexiones.Clear(); conexiones.Add(con); }
            entrantes.Enqueue(new Entrante { de = 0, datos = new[] { MsgRed.Conectado } });
            new Thread(() => Leer(con)) { IsBackground = true, Name = "RedLeer" }.Start();
        }
        catch (Exception e)
        {
            UltimoMensaje = "No se pudo conectar a " + ip + ": " + e.Message;
            entrantes.Enqueue(new Entrante { de = 0, datos = new[] { MsgRed.Desconectado } });
        }
    }

    private static void PrepararSocket(TcpClient c)
    {
        c.NoDelay = true;
        c.ReceiveBufferSize = 1 << 18;
        c.SendBufferSize = 1 << 18;
    }


    // ------------------------------------------------------------ lectura (un hilo por conexión)
    private void Leer(Conexion con)
    {
        byte[] cabecera = new byte[4];
        try
        {
            while (con.viva && !cerrando)
            {
                if (!LeerExacto(con, cabecera, 4)) break;
                int largo = BitConverter.ToInt32(cabecera, 0);
                if (largo <= 0 || largo > 16 * 1024 * 1024) break;
                byte[] datos = new byte[largo];
                if (!LeerExacto(con, datos, largo)) break;
                entrantes.Enqueue(new Entrante { de = con.indice, datos = datos });
            }
        }
        catch (Exception e)
        {
            if (!cerrando && con.viva) Debug.LogWarning("[Red] Lectura (" + con.indice + "): " + e.Message);
        }
        if (!cerrando && con.viva) entrantes.Enqueue(new Entrante { de = con.indice, datos = new[] { MsgRed.Desconectado } });
    }

    private static bool LeerExacto(Conexion con, byte[] b, int n)
    {
        int leidos = 0;
        NetworkStream f = con.flujo;
        if (f == null) return false;
        while (leidos < n)
        {
            int r = f.Read(b, leidos, n - leidos);
            if (r <= 0) return false;
            leidos += r;
        }
        return true;
    }

    // ------------------------------------------------------------ envío
    private static readonly MemoryStream bufferEnvio = new MemoryStream(1 << 16);
    private static readonly BinaryWriter escritor = new BinaryWriter(bufferEnvio, Encoding.UTF8);

    private static byte[] Armar(byte tipo, Action<BinaryWriter> escribir, out int largoTotal)
    {
        bufferEnvio.SetLength(0);
        escritor.Write(0);        // largo (se completa abajo)
        escritor.Write(tipo);
        if (escribir != null) escribir(escritor);
        escritor.Flush();
        largoTotal = (int)bufferEnvio.Length;
        byte[] datos = bufferEnvio.GetBuffer();
        byte[] l = BitConverter.GetBytes(largoTotal - 4);
        Buffer.BlockCopy(l, 0, datos, 0, 4);
        return datos;
    }

    /// <summary>Envía directo por un flujo (antes de tener una conexión armada, por ejemplo para decir "sala llena").</summary>
    private static void EnviarCrudo(NetworkStream f, byte tipo, Action<BinaryWriter> escribir)
    {
        try
        {
            using (MemoryStream m = new MemoryStream())
            using (BinaryWriter w = new BinaryWriter(m, Encoding.UTF8))
            {
                w.Write(0); w.Write(tipo);
                if (escribir != null) escribir(w);
                w.Flush();
                byte[] d = m.ToArray();
                Buffer.BlockCopy(BitConverter.GetBytes(d.Length - 4), 0, d, 0, 4);
                f.Write(d, 0, d.Length);
            }
        }
        catch { }
    }

    /// <summary>
    /// Envía un mensaje: 'escribir' llena el contenido después del tipo. Solo desde el hilo principal.
    /// El anfitrión se lo manda a todos los invitados (o solo a RedJuego.Destino si es 0 o más); el invitado, al anfitrión.
    /// </summary>
    public static void Enviar(byte tipo, Action<BinaryWriter> escribir = null)
    {
        if (inst == null) return;
        int largo = 0;
        byte[] datos = null;
        lock (inst.candadoLista)
        {
            for (int i = 0; i < inst.conexiones.Count; i++)
            {
                Conexion c = inst.conexiones[i];
                if (!c.viva) continue;
                if (Destino >= 0 && c.indice != Destino) continue;
                if (datos == null) datos = Armar(tipo, escribir, out largo);   // se arma una vez y va a todos
                inst.EscribirEn(c, datos, largo);
            }
        }
    }

    /// <summary>Anfitrión: manda un mensaje solo al jugador 'jugador'.</summary>
    public static void EnviarA(int jugador, byte tipo, Action<BinaryWriter> escribir = null)
    {
        int antes = Destino;
        Destino = jugador;
        try { Enviar(tipo, escribir); }
        finally { Destino = antes; }
    }

    private void EscribirEn(Conexion c, byte[] datos, int largo)
    {
        try
        {
            lock (c.candado)
            {
                if (c.flujo != null) c.flujo.Write(datos, 0, largo);
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning("[Red] Envío (" + c.indice + "): " + e.Message);
            if (c.viva)
            {
                c.viva = false;
                entrantes.Enqueue(new Entrante { de = c.indice, datos = new[] { MsgRed.Desconectado } });
            }
        }
    }

    // ------------------------------------------------------------ ciclo (hilo principal)
    private void Update()
    {
        // Anuncio de la partida en la red, una vez por segundo, mientras haya lugar en la sala.
        if (Rol == RolRed.Anfitrion && HayLugar && udpAnuncio != null && Time.unscaledTime >= proximoAnuncio)
        {
            proximoAnuncio = Time.unscaledTime + 1f;
            Anunciar();
        }

        PartidaEncontrada pe;
        while (encontradasHilo.TryDequeue(out pe))
        {
            pe.vista = Time.unscaledTime;
            Encontradas[pe.ip] = pe;
        }

        Entrante en;
        int vueltas = 0;
        while (vueltas++ < 400 && entrantes.TryDequeue(out en))
        {
            byte[] m = en.datos;
            if (m == null || m.Length == 0) continue;
            byte tipo = m[0];
            Conexion con = ConexionDe(en.de);
            if (con != null && tipo != MsgRed.Desconectado) con.ultimoRecibido = Time.unscaledTime;
            if (tipo == MsgRed.Conectado) AlConectar(en.de);
            if (tipo == MsgRed.Desconectado)
            {
                AlDesconectar(en.de, null);
                if (Rol == RolRed.Ninguno) continue;   // se cerró la sesión entera
            }
            if (tipo == MsgRed.Ping) continue;
            if (tipo == MsgRed.Adios)
            {
                string motivo;
                using (BinaryReader rr = new BinaryReader(new MemoryStream(m, 1, m.Length - 1)))
                    motivo = rr.BaseStream.Length > 0 ? rr.ReadString() : "Tu compañero salió de la partida.";
                AlDesconectar(en.de, motivo);
                continue;
            }
            if (AlMensaje != null)
            {
                Remitente = en.de;
                using (BinaryReader r = new BinaryReader(new MemoryStream(m, 1, m.Length - 1), Encoding.UTF8))
                {
                    try { AlMensaje(tipo, r); }
                    catch (Exception e) { Debug.LogError("[Red] Error procesando mensaje " + tipo + ": " + e); }
                }
                Remitente = 0;
            }
        }

        if (Rol != RolRed.Ninguno && Time.unscaledTime >= proximoPing)
        {
            proximoPing = Time.unscaledTime + 1f;
            Enviar(MsgRed.Ping);
            // Quien no responde en 10 s se da por desconectado.
            List<int> caidos = null;
            lock (candadoLista)
            {
                foreach (Conexion c in conexiones)
                    if (c.viva && c.ultimoRecibido > 0f && Time.unscaledTime - c.ultimoRecibido > 10f) (caidos ?? (caidos = new List<int>())).Add(c.indice);
            }
            if (caidos != null)
                foreach (int i in caidos) AlDesconectar(i, EsAnfitrion ? "Un compañero dejó de responder." : "El anfitrión dejó de responder.");
        }
    }

    private void AlConectar(int de)
    {
        Debug.Log("[Red] Conectado como " + Rol + " (" + de + ").");
        Conexion c = ConexionDe(de);
        if (c != null) c.ultimoRecibido = Time.unscaledTime;
        if (Rol == RolRed.Invitado)
            Enviar(MsgRed.Hola, w => { w.Write(Firma); w.Write((SystemInfo.deviceName ?? "INVITADO").ToUpperInvariant()); });
    }

    /// <summary>
    /// Se fue alguien. Invitado: se corta la sesión. Anfitrión: se libera ese lugar; si era el último invitado y estaban
    /// jugando, el anfitrión sigue solo.
    /// </summary>
    private void AlDesconectar(int de, string motivo)
    {
        if (Rol == RolRed.Invitado || Rol == RolRed.Ninguno)
        {
            if (!string.IsNullOrEmpty(motivo)) UltimoMensaje = motivo;
            else if (string.IsNullOrEmpty(UltimoMensaje)) UltimoMensaje = "Se perdió la conexión con el anfitrión.";
            Debug.Log("[Red] Desconectado: " + UltimoMensaje);
            Cerrar(true);
            return;
        }
        Conexion c = ConexionDe(de);
        if (c == null) return;
        bool estaba = c.viva || (MascaraPresentes & (1 << de)) != 0;
        lock (candadoLista)
        {
            if (c.viva) invitadosVivos = Mathf.Max(0, invitadosVivos - 1);
            c.viva = false;
            conexiones.Remove(c);
        }
        try { if (c.flujo != null) c.flujo.Close(); } catch { }
        try { if (c.cliente != null) c.cliente.Close(); } catch { }
        if (!estaba) return;
        string nombre = de >= 0 && de < MaxJugadores && !string.IsNullOrEmpty(NombresJugadores[de]) ? NombresJugadores[de] : "Un compañero";
        MascaraPresentes &= ~(1 << de);
        if (de > 0 && de < MaxJugadores) { NombresJugadores[de] = ""; PersonajesRed[de] = -1; }
        Debug.Log("[Red] Se fue el jugador " + de + ": " + motivo);

        if (partidaIniciada)
        {
            if (!HayConexion())
            {
                UltimoMensaje = string.IsNullOrEmpty(motivo) ? "Tus compañeros salieron de la partida." : motivo;
                Cerrar(true);   // el anfitrión sigue solo
            }
            else MultijugadorNivel.JugadorDesconectado(de, nombre);
        }
        else LobbyRed.JugadorSalio(de, nombre);
    }

    private byte[] DatosAnuncio()
    {
        return Encoding.UTF8.GetBytes(Firma + "|" + nombrePartida + "|" + PisoElegido + "|" + (1 + invitadosVivos) + "|" + JugadoresEsperados);
    }

    private void Anunciar()
    {
        byte[] datos = DatosAnuncio();
        foreach (IPAddress destino in DireccionesDifusion())
        {
            try { udpAnuncio.Send(datos, datos.Length, new IPEndPoint(destino, PuertoDescubrir)); }
            catch { }
        }
    }

    /// <summary>Difusión general y la de cada red local (algunas PC con varias tarjetas solo la reciben así).</summary>
    private static List<IPAddress> DireccionesDifusion()
    {
        List<IPAddress> l = new List<IPAddress> { IPAddress.Broadcast };
        try
        {
            foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                foreach (UnicastIPAddressInformation u in ni.GetIPProperties().UnicastAddresses)
                {
                    if (u.Address.AddressFamily != AddressFamily.InterNetwork || u.IPv4Mask == null) continue;
                    byte[] ip = u.Address.GetAddressBytes(), mascara = u.IPv4Mask.GetAddressBytes();
                    if (mascara.Length != 4) continue;
                    byte[] b = new byte[4];
                    for (int i = 0; i < 4; i++) b[i] = (byte)(ip[i] | ~mascara[i]);
                    IPAddress d = new IPAddress(b);
                    if (!l.Contains(d)) l.Add(d);
                }
            }
        }
        catch { }
        return l;
    }

    /// <summary>La IP de este equipo en la red local (para dictársela al compañero).</summary>
    public static string IpLocal()
    {
        string respaldo = null;
        try
        {
            foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                IPInterfaceProperties prop = ni.GetIPProperties();
                bool conPuerta = false;
                foreach (GatewayIPAddressInformation g in prop.GatewayAddresses)
                    if (g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any)) conPuerta = true;
                foreach (UnicastIPAddressInformation u in prop.UnicastAddresses)
                {
                    if (u.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                    string s = u.Address.ToString();
                    if (s.StartsWith("169.254.")) continue;
                    if (conPuerta) return s;
                    if (respaldo == null) respaldo = s;
                }
            }
        }
        catch { }
        if (respaldo != null) return respaldo;
        try
        {
            foreach (IPAddress a in Dns.GetHostEntry(Dns.GetHostName()).AddressList)
                if (a.AddressFamily == AddressFamily.InterNetwork) return a.ToString();
        }
        catch { }
        return "?";
    }


    // ------------------------------------------------------------ atajos del juego
    /// <summary>Invitado: pide su furia (K + L) al anfitrión.</summary>
    public static void EnviarIra() { MultijugadorNivel.PedirIra(); }

    /// <summary>Anfitrión: el personaje del jugador 'jugador' pisó un "?": el dato se muestra en su pantalla.</summary>
    public static void EnviarDatoUtil(int indice, bool primeraVez, int jugador = 1)
    {
        EnviarA(jugador, MsgRed.Evento, w => { w.Write(EvRed.DatoUtil); w.Write(indice); w.Write(primeraVez); });
    }

    // ------------------------------------------------------------ sesión
    /// <summary>Empieza la partida en red (todos ya eligieron personaje). El anfitrión deja de recibir invitados.</summary>
    public static void MarcarPartidaIniciada()
    {
        partidaIniciada = true;
        if (inst != null && EsAnfitrion)
        {
            try { if (inst.udpAnuncio != null) inst.udpAnuncio.Close(); } catch { }
            inst.udpAnuncio = null;
        }
    }

    /// <summary>Invitado: el anfitrión le dio su número de jugador (al entrar a la sala).</summary>
    public static void FijarMiIndice(int indice) { MiIndice = Mathf.Clamp(indice, 0, MaxJugadores - 1); }

    /// <summary>Anfitrión: el invitado 'indice' saludó (queda presente en la sala con su nombre).</summary>
    public static void RegistrarInvitado(int indice, string nombre)
    {
        if (indice <= 0 || indice >= MaxJugadores) return;
        MascaraPresentes |= 1 << indice;
        NombresJugadores[indice] = nombre ?? "";
    }

    /// <summary>Anfitrión: echa a un invitado de la sala (por ejemplo, con otra versión del juego).</summary>
    public static void Expulsar(int indice, string motivo)
    {
        if (inst == null || !EsAnfitrion) return;
        EnviarA(indice, MsgRed.Adios, w => w.Write(motivo ?? ""));
        inst.AlDesconectar(indice, motivo);
    }

    /// <summary>Termina la sesión: manda un adiós a los demás antes de cerrar.</summary>
    public static void Salir(string motivo = null)
    {
        if (inst == null) return;
        if (inst.HayConexion()) Enviar(MsgRed.Adios, w => w.Write(motivo ?? "Tu compañero salió de la partida."));
        inst.Cerrar(false);
    }

    private void Cerrar(bool avisarJuego)
    {
        bool estabaJugando = partidaIniciada;
        cerrando = true;
        try { if (oyente != null) oyente.Stop(); } catch { }
        oyente = null;
        lock (candadoLista)
        {
            foreach (Conexion c in conexiones)
            {
                c.viva = false;
                try { if (c.flujo != null) c.flujo.Close(); } catch { }
                try { if (c.cliente != null) c.cliente.Close(); } catch { }
            }
            conexiones.Clear();
            invitadosVivos = 0;
        }
        try { if (udpAnuncio != null) udpAnuncio.Close(); } catch { }
        udpAnuncio = null;
        try { if (udpSondeo != null) udpSondeo.Close(); } catch { }
        udpSondeo = null;
        DejarDeBuscar();
        Rol = RolRed.Ninguno;
        partidaIniciada = false;
        MascaraPresentes = 1;
        Temporada.QuitarRemoto();   // el invitado vuelve a su propia ambientación
        if (avisarJuego)
        {
            if (estabaJugando) MultijugadorNivel.ConexionPerdida();
            else LobbyRed.AvisarDesconexion();
        }
    }

    private void OnApplicationQuit() { Salir("Un compañero cerró el juego."); }
    private void OnDestroy() { if (inst == this) { Cerrar(false); inst = null; } }

    // ------------------------------------------------------------ Android: recibir difusiones Wi-Fi
    private void AdquirirMulticastAndroid()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            using (AndroidJavaClass jugador = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            {
                AndroidJavaObject actividad = jugador.GetStatic<AndroidJavaObject>("currentActivity");
                AndroidJavaObject wifi = actividad.Call<AndroidJavaObject>("getSystemService", "wifi");
                bloqueoMulticast = wifi.Call<AndroidJavaObject>("createMulticastLock", "reparalofranz");
                bloqueoMulticast.Call("setReferenceCounted", false);
                bloqueoMulticast.Call("acquire");
            }
        }
        catch (Exception e) { Debug.LogWarning("[Red] Sin bloqueo multicast: " + e.Message); }
#endif
    }

    private void LiberarMulticastAndroid()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        try { if (bloqueoMulticast != null) bloqueoMulticast.Call("release"); } catch { }
        bloqueoMulticast = null;
#endif
    }

    // ------------------------------------------------------------ escenas
    private void OnEnable() { SceneManager.sceneLoaded += AlCargarEscena; }
    private void OnDisable() { SceneManager.sceneLoaded -= AlCargarEscena; }

    /// <summary>El anfitrión cambió de escena: los invitados lo siguen (con los datos de la partida para la pantalla final).</summary>
    private void AlCargarEscena(Scene escena, LoadSceneMode modo)
    {
        if (!EnPartida) return;
        if (EsAnfitrion)
        {
            if (escena.name == Escenas.MenuPrincipal)
            {
                Salir("La partida terminó.");
                return;
            }
            // El nivel final (la fachada) también se juega entre todos.
            EnviarCargar(escena.name);
        }
    }

    /// <summary>Anfitrión: avisa a los invitados qué escena cargar y con qué datos de la partida.</summary>
    public static void EnviarCargar(string escena)
    {
        Enviar(MsgRed.Cargar, w =>
        {
            w.Write(escena);
            w.Write(GameSession.PisoActual);
            w.Write(GameSession.PuntosAcumulados);
            w.Write(GameSession.VidasAlEmpezarPiso);
            w.Write(GameSession.Puntaje);
            w.Write(GameSession.Victoria);
            w.Write(GameSession.HayDatosDerrumbe);
            w.Write(GameSession.Reparaciones);
            w.Write(GameSession.PorcentajeDestruido);
            w.Write((byte)Dificultad.Actual);         // la dificultad la elige quien crea la partida
            w.Write(GameSession.Supervivencia);
            w.Write((byte)Temporada.Actual);          // todos ven la misma temporada (Navidad, Halloween...)
            w.Write((byte)JugadoresEsperados);
            w.Write((byte)MascaraPresentes);
            for (int i = 0; i < MaxJugadores; i++) w.Write(PersonajesRed[i]);
            for (int i = 0; i < MaxJugadores; i++) w.Write(NombresJugadores[i] ?? "");
        });
    }
}
