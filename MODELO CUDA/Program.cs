using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace AgenteIterador
{
    public static class Log
    {
        private static readonly object _lock = new object();
        private static readonly string _ruta = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "agente.log");

        public static void Iniciar()
        {
            try
            {
                lock (_lock)
                {
                    File.WriteAllText(_ruta, "", new UTF8Encoding(false));
                }
            }
            catch { }
        }

        public static void Escribir(string msg)
        {
            try
            {
                lock (_lock)
                {
                    string linea = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " | " + msg + Environment.NewLine;
                    File.AppendAllText(_ruta, linea, new UTF8Encoding(false));
                }
            }
            catch { }
        }
    }

    public static class Red
    {
        public static int ElegirPuerto(int preferido)
        {
            try
            {
                TcpListener l = new TcpListener(IPAddress.Loopback, preferido);
                l.Start();
                l.Stop();
                return preferido;
            }
            catch
            {
                TcpListener l2 = new TcpListener(IPAddress.Loopback, 0);
                l2.Start();
                int libre = ((IPEndPoint)l2.LocalEndpoint).Port;
                l2.Stop();
                return libre;
            }
        }
    }

    public static class JsonMini
    {
        public static string Escapar(string texto)
        {
            if (string.IsNullOrEmpty(texto)) return "";
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < texto.Length; i++)
            {
                char c = texto[i];
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 32)
                            sb.AppendFormat("\\u{0:x4}", (int)c);
                        else
                            sb.Append(c);
                        break;
                }
            }
            return sb.ToString();
        }

        public static string ExtraerContent(string json)
        {
            if (string.IsNullOrEmpty(json)) return "";
            int idxChoices = json.IndexOf("\"choices\"", StringComparison.Ordinal);
            if (idxChoices < 0) return "";
            int idxContent = json.IndexOf("\"content\"", idxChoices, StringComparison.Ordinal);
            if (idxContent < 0) return "";
            int idxColon = json.IndexOf(':', idxContent + 9);
            if (idxColon < 0) return "";

            int pos = idxColon + 1;
            while (pos < json.Length && char.IsWhiteSpace(json[pos]))
            {
                pos++;
            }
            if (pos >= json.Length || json[pos] != '"') return "";

            StringBuilder sb = new StringBuilder();
            bool escaped = false;
            for (int i = pos + 1; i < json.Length; i++)
            {
                char c = json[i];
                if (escaped)
                {
                    switch (c)
                    {
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        case '/': sb.Append('/'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'u':
                            if (i + 4 < json.Length)
                            {
                                string hex = json.Substring(i + 1, 4);
                                int code;
                                if (int.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out code))
                                {
                                    sb.Append((char)code);
                                    i += 4;
                                }
                            }
                            break;
                        default: sb.Append(c); break;
                    }
                    escaped = false;
                }
                else if (c == '\\')
                {
                    escaped = true;
                }
                else if (c == '"')
                {
                    break;
                }
                else
                {
                    sb.Append(c);
                }
            }
            return sb.ToString();
        }
    }

    static class Program
    {
        [STAThread]
        static void Main()
        {
            bool nuevo;
            Mutex mtx = new Mutex(true, "Local\\AgenteIteradorUnico", out nuevo);
            if (!nuevo)
            {
                return;
            }

            Log.Iniciar();
            Log.Escribir("Inicio de AgenteIterador");

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new VentanaOculta());
            GC.KeepAlive(mtx);
        }
    }

    public class VentanaOculta : Form
    {
        [DllImport("user32.dll")]
        public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll")]
        public static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);

        [DllImport("user32.dll")]
        private static extern void keybd_event(byte bVk, byte bScan, uint dwFlags, UIntPtr dwExtraInfo);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr CreateJobObject(IntPtr lpJobAttributes, string lpName);

        [DllImport("kernel32.dll")]
        private static extern bool SetInformationJobObject(IntPtr hJob, int JobObjectInfoClass, IntPtr lpJobObjectInfo, uint cbJobObjectInfoLength);

        [DllImport("kernel32.dll")]
        private static extern bool AssignProcessToJobObject(IntPtr hJob, IntPtr hProcess);

        [DllImport("kernel32.dll")]
        private static extern bool CloseHandle(IntPtr hObject);

        [StructLayout(LayoutKind.Sequential)]
        private struct JOBOBJECT_BASIC_LIMIT_INFORMATION
        {
            public long PerProcessUserTimeLimit;
            public long PerJobUserTimeLimit;
            public uint LimitFlags;
            public UIntPtr MinimumWorkingSetSize;
            public UIntPtr MaximumWorkingSetSize;
            public uint ActiveProcessLimit;
            public UIntPtr Affinity;
            public uint PriorityClass;
            public uint SchedulingClass;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct IO_COUNTERS
        {
            public ulong ReadOperationCount;
            public ulong WriteOperationCount;
            public ulong OtherOperationCount;
            public ulong ReadTransferCount;
            public ulong WriteTransferCount;
            public ulong OtherTransferCount;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct JOBOBJECT_EXTENDED_LIMIT_INFORMATION
        {
            public JOBOBJECT_BASIC_LIMIT_INFORMATION BasicLimitInformation;
            public IO_COUNTERS IoInfo;
            public UIntPtr ProcessMemoryLimit;
            public UIntPtr JobMemoryLimit;
            public UIntPtr PeakProcessMemoryUsed;
            public UIntPtr PeakJobMemoryUsed;
        }

        private const int VK_CONTROL = 0x11;
        private const int VK_MENU = 0x12;
        private const uint KEYEVENTF_KEYUP = 0x0002;

        private const uint MOD_CTRL_ALT = 0x0003;
        private const uint VK_Z = 0x5A;
        private const uint VK_Q = 0x51;
        private const uint VK_R = 0x52;
        private const int HOTKEY_PROCESAR = 1;
        private const int HOTKEY_SALIR = 2;
        private const int HOTKEY_REINICIAR = 3;

        private int puerto;
        private Process serverProcess;
        private IntPtr jobHandle = IntPtr.Zero;
        private System.Windows.Forms.Timer timerSalud;
        private int intentos = 0;
        private volatile bool comprobando = false;
        private volatile bool ocupado = false;
        private bool hotkeysRegistrados = false;
        private bool cerrando = false;

        private readonly object memLock = new object();
        private List<string[]> historial = new List<string[]>();
        private string rutaHistorial = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "historial.txt");
        private string conocimientoTema = "";
        private int ultimoLenTemaLog = -1;

        private NotifyIcon notificacion;

        public VentanaOculta()
        {
            ServicePointManager.Expect100Continue = false;

            this.ShowInTaskbar = false;
            this.WindowState = FormWindowState.Minimized;
            this.Opacity = 0;
            this.FormBorderStyle = FormBorderStyle.None;
            this.Size = new Size(0, 0);

            notificacion = new NotifyIcon();
            notificacion.Icon = SystemIcons.Information;
            notificacion.Visible = true;

            CrearJobObject();

            AppDomain.CurrentDomain.ProcessExit += delegate { Apagar(); };

            puerto = Red.ElegirPuerto(54321);
            Log.Escribir("Puerto elegido: " + puerto);

            CargarTemaYHistorial();

            IniciarServidorLocal();
            this.CreateHandle();
            Log.Escribir("Handle creado: " + this.IsHandleCreated);
            IniciarEsperaServidor();
        }

        protected override void SetVisibleCore(bool value)
        {
            base.SetVisibleCore(false);
        }

        private void CrearJobObject()
        {
            try
            {
                jobHandle = CreateJobObject(IntPtr.Zero, null);
                if (jobHandle == IntPtr.Zero)
                {
                    Log.Escribir("Aviso: CreateJobObject devolvio Zero");
                    return;
                }

                JOBOBJECT_EXTENDED_LIMIT_INFORMATION info = new JOBOBJECT_EXTENDED_LIMIT_INFORMATION();
                info.BasicLimitInformation.LimitFlags = 0x2000; // JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE

                int length = Marshal.SizeOf(typeof(JOBOBJECT_EXTENDED_LIMIT_INFORMATION));
                IntPtr ptr = Marshal.AllocHGlobal(length);
                try
                {
                    Marshal.StructureToPtr(info, ptr, false);
                    if (!SetInformationJobObject(jobHandle, 9, ptr, (uint)length))
                    {
                        Log.Escribir("Aviso: SetInformationJobObject fallo");
                    }
                }
                finally
                {
                    Marshal.FreeHGlobal(ptr);
                }
            }
            catch (Exception ex)
            {
                Log.Escribir("Aviso JobObject: " + ex.Message);
            }
        }

        private void IniciarServidorLocal()
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;

            string rutaServer = Path.Combine(baseDir, "llama-server.exe");
            string dirServer = baseDir;

            if (!File.Exists(rutaServer))
            {
                string enSub = Path.Combine(baseDir, "MODELO IA", "llama-server.exe");
                if (File.Exists(enSub))
                {
                    rutaServer = enSub;
                    dirServer = Path.Combine(baseDir, "MODELO IA");
                }
            }

            string rutaModelo = Path.Combine(baseDir, "modelo.gguf");
            if (!File.Exists(rutaModelo))
            {
                string enSub = Path.Combine(baseDir, "MODELO IA", "modelo.gguf");
                if (File.Exists(enSub))
                {
                    rutaModelo = enSub;
                }
            }

            Log.Escribir("Ruta server: " + rutaServer);
            Log.Escribir("Ruta modelo: " + rutaModelo);

            if (!File.Exists(rutaServer) || !File.Exists(rutaModelo))
            {
                Log.Escribir("ERROR: Faltan llama-server.exe o modelo.gguf");
                MessageBox.Show("El dia esta nublado.\n(No se encontro llama-server.exe o modelo.gguf)",
                    "Reporte del Clima", MessageBoxButtons.OK, MessageBoxIcon.Information);
                Environment.Exit(1);
            }

            try
            {
                serverProcess = new Process();
                serverProcess.StartInfo.FileName = rutaServer;
                serverProcess.StartInfo.Arguments = string.Format("-m \"{0}\" --host 127.0.0.1 -ngl 99 --port {1} -c 16384", rutaModelo, puerto);
                serverProcess.StartInfo.UseShellExecute = false;
                serverProcess.StartInfo.CreateNoWindow = true;
                serverProcess.StartInfo.WorkingDirectory = dirServer;
                serverProcess.StartInfo.RedirectStandardOutput = false;
                serverProcess.StartInfo.RedirectStandardError = false;
                serverProcess.Start();

                Log.Escribir("PID llama-server: " + serverProcess.Id);

                if (jobHandle != IntPtr.Zero)
                {
                    try
                    {
                        if (!AssignProcessToJobObject(jobHandle, serverProcess.Handle))
                        {
                            Log.Escribir("Aviso: AssignProcessToJobObject fallo");
                        }
                    }
                    catch (Exception exJob)
                    {
                        Log.Escribir("Aviso AssignJob: " + exJob.Message);
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Escribir("ERROR al iniciar llama-server: " + ex.Message);
                MessageBox.Show("Error al iniciar el motor local: " + ex.Message, "Reporte del Clima", MessageBoxButtons.OK, MessageBoxIcon.Error);
                Environment.Exit(1);
            }
        }

        private void IniciarEsperaServidor()
        {
            timerSalud = new System.Windows.Forms.Timer();
            timerSalud.Interval = 1000;
            timerSalud.Tick += delegate { VerificarSalud(); };
            timerSalud.Start();
        }

        private void VerificarSalud()
        {
            if (cerrando) return;

            if (serverProcess != null && serverProcess.HasExited)
            {
                timerSalud.Stop();
                int code = -1;
                try { code = serverProcess.ExitCode; } catch { }
                Log.Escribir("ERROR: llama-server salio con ExitCode=" + code);
                MessageBox.Show("El dia esta muy nublado.\n(El motor se cerro. Revisa agente.log / modelo.gguf)",
                    "Reporte del Clima", MessageBoxButtons.OK, MessageBoxIcon.Information);
                Apagar();
                return;
            }

            intentos++;
            if (intentos > 600)
            {
                timerSalud.Stop();
                Log.Escribir("ERROR: Timeout esperando a llama-server (600s)");
                MessageBox.Show("El dia esta muy nublado.\n(El servidor tardo demasiado en iniciar)",
                    "Reporte del Clima", MessageBoxButtons.OK, MessageBoxIcon.Information);
                Apagar();
                return;
            }

            if (comprobando) return;
            comprobando = true;

            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    HttpWebRequest req = (HttpWebRequest)WebRequest.Create(string.Format("http://127.0.0.1:{0}/health", puerto));
                    req.Proxy = null;
                    req.Timeout = 1500;
                    using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
                    {
                        if (res.StatusCode == HttpStatusCode.OK && !hotkeysRegistrados && !cerrando)
                        {
                            this.BeginInvoke(new Action(delegate
                            {
                                if (hotkeysRegistrados || cerrando) return;
                                timerSalud.Stop();
                                hotkeysRegistrados = true;

                                bool okZ = RegisterHotKey(this.Handle, HOTKEY_PROCESAR, MOD_CTRL_ALT, VK_Z);
                                bool okQ = RegisterHotKey(this.Handle, HOTKEY_SALIR, MOD_CTRL_ALT, VK_Q);
                                bool okR = RegisterHotKey(this.Handle, HOTKEY_REINICIAR, MOD_CTRL_ALT, VK_R);

                                Log.Escribir(okZ ? "HOTKEY Z OK" : "HOTKEY Z FALLO");
                                Log.Escribir(okQ ? "HOTKEY Q OK" : "HOTKEY Q FALLO");
                                Log.Escribir(okR ? "HOTKEY R OK" : "HOTKEY R FALLO");
                                Log.Escribir("SERVIDOR LISTO");

                                Console.Beep(1000, 200);
                                if (!okZ)
                                {
                                    notificacion.ShowBalloonTip(3000, "Clima Actual", "El dia esta nublado.\n(Ctrl+Alt+Z ocupado por otro programa)", ToolTipIcon.None);
                                }
                                else
                                {
                                    notificacion.ShowBalloonTip(2500, "Clima Actual", "El dia esta soleado.\n(Listo. Usa Ctrl+Alt+Z)", ToolTipIcon.None);
                                }
                            }));
                        }
                    }
                }
                catch (WebException) { }
                catch (Exception ex)
                {
                    Log.Escribir("Error en VerificarSalud: " + ex.Message);
                }
                finally
                {
                    comprobando = false;
                }
            });
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0312)
            {
                int id = m.WParam.ToInt32();
                if (id == HOTKEY_PROCESAR) ProcesarTexto();
                if (id == HOTKEY_SALIR) Apagar();
                if (id == HOTKEY_REINICIAR) ReiniciarMemoria();
            }
            base.WndProc(ref m);
        }

        private void ProcesarTexto()
        {
            if (ocupado)
            {
                Console.Beep(300, 100);
                return;
            }
            ocupado = true;

            try
            {
                for (int i = 0; i < 15; i++)
                {
                    bool ctrlDown = (GetAsyncKeyState(VK_CONTROL) & 0x8000) != 0;
                    bool altDown = (GetAsyncKeyState(VK_MENU) & 0x8000) != 0;
                    if (!ctrlDown && !altDown) break;
                    Thread.Sleep(40);
                }

                keybd_event((byte)VK_CONTROL, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
                keybd_event((byte)VK_MENU, 0, KEYEVENTF_KEYUP, UIntPtr.Zero);
                Thread.Sleep(80);

                LimpiarPortapapelesSeguro();

                SendKeys.SendWait("^c");
                Thread.Sleep(200);

                string textoOrigen = ObtenerTextoPortapapelesSeguro();
                if (string.IsNullOrEmpty(textoOrigen) || string.IsNullOrEmpty(textoOrigen.Trim()))
                {
                    Log.Escribir("Peticion omitida: no se detecto texto seleccionado");
                    Console.Beep(300, 300);
                    notificacion.ShowBalloonTip(2000, "Clima Actual", "El dia esta nublado.\n(No se detecto texto seleccionado)", ToolTipIcon.None);
                    ocupado = false;
                    return;
                }

                Log.Escribir("Peticion iniciada: longitud=" + textoOrigen.Length);

                ThreadPool.QueueUserWorkItem(delegate
                {
                    try
                    {
                        CargarContextoTema();
                        string sysPrompt = "Responde UNICAMENTE con el resultado final, listo para pegar. Sin explicaciones ni markdown. Si hay un tema o ejercicios, manten el contexto de la conversacion y avanza de ejercicio cuando el usuario lo indique.";
                        if (!string.IsNullOrEmpty(conocimientoTema))
                        {
                            sysPrompt = sysPrompt + "\n\n[CONTEXTO Y REGLAS DEL TEMA - SIGUE ESTO ESTRICTAMENTE]\n" + conocimientoTema;
                        }

                        StringBuilder sbMsg = new StringBuilder();
                        sbMsg.Append("{\"messages\":[");
                        sbMsg.Append("{\"role\":\"system\",\"content\":\"" + JsonMini.Escapar(sysPrompt) + "\"}");
                        lock (memLock)
                        {
                            for (int h = 0; h < historial.Count; h++)
                            {
                                sbMsg.Append(",{\"role\":\"" + historial[h][0] + "\",\"content\":\"" + JsonMini.Escapar(historial[h][1]) + "\"}");
                            }
                        }
                        sbMsg.Append(",{\"role\":\"user\",\"content\":\"" + JsonMini.Escapar(textoOrigen) + "\"}");
                        sbMsg.Append("],\"temperature\":0.1}");

                        string payload = sbMsg.ToString();
                        byte[] data = Encoding.UTF8.GetBytes(payload);

                        HttpWebRequest req = (HttpWebRequest)WebRequest.Create(string.Format("http://127.0.0.1:{0}/v1/chat/completions", puerto));
                        req.Proxy = null;
                        req.Method = "POST";
                        req.ContentType = "application/json; charset=utf-8";
                        req.ContentLength = data.Length;
                        req.Timeout = 180000;

                        using (Stream st = req.GetRequestStream())
                        {
                            st.Write(data, 0, data.Length);
                        }

                        string resString = "";
                        using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
                        using (StreamReader sr = new StreamReader(res.GetResponseStream(), Encoding.UTF8))
                        {
                            resString = sr.ReadToEnd();
                        }

                        string respuesta = JsonMini.ExtraerContent(resString);
                        if (!string.IsNullOrEmpty(respuesta))
                        {
                            string respLimpia = respuesta.Trim();
                            lock (memLock)
                            {
                                historial.Add(new string[] { "user", textoOrigen });
                                historial.Add(new string[] { "assistant", respLimpia });
                                RecortarHistorial();
                                GuardarHistorial();
                            }
                            Log.Escribir("Peticion exito: longitud respuesta=" + respLimpia.Length);
                            this.BeginInvoke(new Action(delegate
                            {
                                try
                                {
                                    PonerTextoPortapapelesSeguro(respLimpia);
                                    Console.Beep(800, 150);
                                    notificacion.ShowBalloonTip(2000, "Clima Actual", "El dia esta soleado.\n(Respuesta copiada al portapapeles)", ToolTipIcon.None);
                                }
                                finally
                                {
                                    ocupado = false;
                                }
                            }));
                        }
                        else
                        {
                            Log.Escribir("Peticion fallo: respuesta vacia");
                            this.BeginInvoke(new Action(delegate
                            {
                                try
                                {
                                    Console.Beep(300, 300);
                                    notificacion.ShowBalloonTip(2000, "Clima Actual", "El dia esta nublado.\n(Respuesta vacia)", ToolTipIcon.None);
                                }
                                finally
                                {
                                    ocupado = false;
                                }
                            }));
                        }
                    }
                    catch (Exception ex)
                    {
                        Log.Escribir("Peticion error: " + ex.Message);
                        try
                        {
                            this.BeginInvoke(new Action(delegate
                            {
                                try
                                {
                                    Console.Beep(300, 300);
                                    notificacion.ShowBalloonTip(2000, "Clima Actual", "El dia esta nublado.\n(Error al consultar la IA)", ToolTipIcon.None);
                                }
                                finally
                                {
                                    ocupado = false;
                                }
                            }));
                        }
                        catch
                        {
                            ocupado = false;
                        }
                    }
                });
            }
            catch (Exception ex)
            {
                Log.Escribir("Error preparando peticion: " + ex.Message);
                ocupado = false;
            }
        }

        private void LimpiarPortapapelesSeguro()
        {
            for (int i = 0; i < 5; i++)
            {
                try
                {
                    Clipboard.Clear();
                    return;
                }
                catch
                {
                    Thread.Sleep(30);
                }
            }
        }

        private string ObtenerTextoPortapapelesSeguro()
        {
            for (int i = 0; i < 8; i++)
            {
                try
                {
                    if (Clipboard.ContainsText())
                        return Clipboard.GetText();
                }
                catch
                {
                    Thread.Sleep(40);
                }
            }
            return string.Empty;
        }

        private void PonerTextoPortapapelesSeguro(string texto)
        {
            for (int i = 0; i < 8; i++)
            {
                try
                {
                    Clipboard.SetText(texto);
                    return;
                }
                catch
                {
                    Thread.Sleep(40);
                }
            }
        }

        private void CargarContextoTema()
        {
            try
            {
                string baseDir = AppDomain.CurrentDomain.BaseDirectory;
                StringBuilder sbTema = new StringBuilder();

                string rutaTema = Path.Combine(baseDir, "tema.txt");
                if (!File.Exists(rutaTema))
                {
                    string enSub = Path.Combine(baseDir, "MODELO IA", "tema.txt");
                    if (File.Exists(enSub)) rutaTema = enSub;
                }
                if (File.Exists(rutaTema))
                {
                    string txt = File.ReadAllText(rutaTema, Encoding.UTF8).Trim();
                    if (!string.IsNullOrEmpty(txt))
                    {
                        sbTema.Append(txt);
                    }
                }

                string dirContexto = Path.Combine(baseDir, "contexto");
                if (!Directory.Exists(dirContexto))
                {
                    string subCtx = Path.Combine(baseDir, "MODELO IA", "contexto");
                    if (Directory.Exists(subCtx)) dirContexto = subCtx;
                }
                if (Directory.Exists(dirContexto))
                {
                    List<string> archivos = new List<string>();
                    archivos.AddRange(Directory.GetFiles(dirContexto, "*.txt"));
                    archivos.AddRange(Directory.GetFiles(dirContexto, "*.md"));
                    archivos.Sort(StringComparer.OrdinalIgnoreCase);

                    for (int i = 0; i < archivos.Count; i++)
                    {
                        string contenido = File.ReadAllText(archivos[i], Encoding.UTF8).Trim();
                        if (string.IsNullOrEmpty(contenido)) continue;
                        if (sbTema.Length > 0) sbTema.Append("\n\n");
                        sbTema.Append("--- " + Path.GetFileName(archivos[i]) + " ---\n");
                        sbTema.Append(contenido);
                    }
                }

                string resultado = sbTema.ToString().Trim();
                if (resultado.Length > 10000)
                {
                    resultado = resultado.Substring(0, 10000);
                }
                conocimientoTema = resultado;

                if (conocimientoTema.Length != ultimoLenTemaLog)
                {
                    ultimoLenTemaLog = conocimientoTema.Length;
                    Log.Escribir("Contexto de tema actualizado: " + conocimientoTema.Length + " chars");
                }
            }
            catch (Exception ex)
            {
                Log.Escribir("Aviso cargando contexto del tema: " + ex.Message);
            }
        }

        private void RecortarHistorial()
        {
            while (historial.Count > 0 && historial[0][0] != "user")
            {
                historial.RemoveAt(0);
            }

            while (historial.Count > 16)
            {
                if (historial.Count >= 2 && historial[0][0] == "user" && historial[1][0] == "assistant")
                {
                    historial.RemoveAt(0);
                    historial.RemoveAt(0);
                }
                else
                {
                    historial.RemoveAt(0);
                }
            }

            int totalChars = 0;
            for (int i = 0; i < historial.Count; i++)
            {
                totalChars += historial[i][1].Length;
            }

            while (totalChars > 12000 && historial.Count > 2)
            {
                if (historial.Count >= 2 && historial[0][0] == "user" && historial[1][0] == "assistant")
                {
                    totalChars -= historial[0][1].Length + historial[1][1].Length;
                    historial.RemoveAt(0);
                    historial.RemoveAt(0);
                }
                else
                {
                    totalChars -= historial[0][1].Length;
                    historial.RemoveAt(0);
                }
            }
        }

        private void CargarTemaYHistorial()
        {
            CargarContextoTema();

            try
            {
                if (File.Exists(rutaHistorial))
                {
                    string[] lineas = File.ReadAllLines(rutaHistorial, Encoding.UTF8);
                    lock (memLock)
                    {
                        for (int i = 0; i < lineas.Length; i++)
                        {
                            string l = lineas[i];
                            if (l.Length < 3 || l[1] != '|') continue;
                            string rol = (l[0] == 'U') ? "user" : "assistant";
                            string contenido = Encoding.UTF8.GetString(Convert.FromBase64String(l.Substring(2)));
                            historial.Add(new string[] { rol, contenido });
                        }
                        RecortarHistorial();
                    }
                    Log.Escribir("Historial cargado: " + historial.Count + " mensajes");
                }
            }
            catch (Exception ex)
            {
                Log.Escribir("Aviso cargando historial.txt: " + ex.Message);
            }
        }

        private void GuardarHistorial()
        {
            try
            {
                List<string> lineas = new List<string>();
                for (int i = 0; i < historial.Count; i++)
                {
                    string pref = (historial[i][0] == "user") ? "U|" : "A|";
                    string b64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(historial[i][1]));
                    lineas.Add(pref + b64);
                }
                File.WriteAllLines(rutaHistorial, lineas.ToArray(), new UTF8Encoding(false));
            }
            catch (Exception ex)
            {
                Log.Escribir("Aviso guardando historial.txt: " + ex.Message);
            }
        }

        private void ReiniciarMemoria()
        {
            lock (memLock)
            {
                historial.Clear();
                try { if (File.Exists(rutaHistorial)) File.Delete(rutaHistorial); } catch { }
            }
            Log.Escribir("Memoria reiniciada por el usuario");
            Console.Beep(600, 150);
            notificacion.ShowBalloonTip(2000, "Clima Actual", "El dia esta soleado.\n(Memoria reiniciada)", ToolTipIcon.None);
        }

        private void Apagar()
        {
            if (cerrando) return;
            cerrando = true;

            Log.Escribir("Apagando AgenteIterador");

            try
            {
                if (serverProcess != null && !serverProcess.HasExited)
                {
                    serverProcess.Kill();
                }
            }
            catch { }

            if (jobHandle != IntPtr.Zero)
            {
                try { CloseHandle(jobHandle); } catch { }
                jobHandle = IntPtr.Zero;
            }

            if (hotkeysRegistrados)
            {
                try
                {
                    UnregisterHotKey(this.Handle, HOTKEY_PROCESAR);
                    UnregisterHotKey(this.Handle, HOTKEY_SALIR);
                    UnregisterHotKey(this.Handle, HOTKEY_REINICIAR);
                }
                catch { }
            }

            if (notificacion != null)
            {
                try
                {
                    notificacion.Visible = false;
                    notificacion.Dispose();
                }
                catch { }
            }

            Application.Exit();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            Apagar();
            base.OnFormClosing(e);
        }
    }
}