using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.Networking;
#if UNITY_EDITOR || UNITY_STANDALONE
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
#endif

namespace Workshop
{
    /// <summary>
    /// Получает показания ЧПУ по HTTPS с заданным интервалом реального времени.
    /// До первого ответа использует локальный снимок, при ошибке сохраняет последние корректные данные.
    /// </summary>
    public sealed class CncFeed : MonoBehaviour, ICncSource
    {
        private const string Url = "https://karasevv.com/test/mt_data.json";
        private const int TimeoutSeconds = 8;

        public TextAsset snapshot;
        public float interval = 5f;

        private double lastStart;
        private UnityWebRequest request;
#if UNITY_EDITOR || UNITY_STANDALONE
        private CancellationTokenSource cancellation;
        private Task<string> alternate;
#endif

        public Machine Data { get; private set; }
        public bool Online { get; private set; }
        public bool Busy { get; private set; }
        public bool HasLiveData { get; private set; }
        public bool UsedAlternateDns { get; private set; }
        public string Error { get; private set; } = "";
        public string LastPoll { get; private set; } = "";
        public int Attempts { get; private set; }
        public int Successes { get; private set; }

        /// <summary>Проверяет локальный снимок и ответ сервера одним разборщиком. При успехе возвращает данные через machine.</summary>
        public static bool TryParse(string json, out Machine machine) =>
            MachineJson.TryParse(json, out machine);

        /// <summary>Начинает асинхронный GET по таймеру или команде оператора, если предыдущий запрос уже завершён.</summary>
        public void Refresh()
        {
            if (!isActiveAndEnabled || Busy) return;

            Busy = true;
            Attempts++;
            lastStart = Time.realtimeSinceStartupAsDouble;
            try
            {
                request = UnityWebRequest.Get(Url);
                request.timeout = TimeoutSeconds;
                request.redirectLimit = 0;
                request.SendWebRequest();
            }
            catch (Exception)
            {
                request?.Dispose();
                request = null;
                Finish(null, "Запрос недоступен");
            }
        }

#if UNITY_EDITOR || UNITY_STANDALONE
        /// <summary>Распознаёт по тексту ошибки сбой определения IP-адреса сервера, при котором стоит попробовать резервный запрос.</summary>
        private static bool IsDnsError(string error)
        {
            if (string.IsNullOrEmpty(error)) return false;
            string message = error.ToLowerInvariant();
            return message.Contains("resolve destination host") || message.Contains("resolve host") ||
                   message.Contains("resolve the host") || message.Contains("name resolution") ||
                   message.Contains("name or service not known") || message.Contains("no such host");
        }

        /// <summary>
        /// Запрашивает тот же адрес через системный curl с заранее заданным IP и проверкой сертификата домена.
        /// Возвращает тело ответа при HTTP 200 или null при ошибке либо отмене.
        /// </summary>
        private static async Task<string> FetchWithCurl(CancellationToken token)
        {
            if (token.IsCancellationRequested) return null;
            try
            {
#if UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
                string curl = System.IO.Path.Combine(Environment.SystemDirectory, "curl.exe");
#else
                const string curl = "/usr/bin/curl";
#endif
                // Игнорируем настройки curlrc и сохраняем исходное имя хоста для SNI и проверки сертификата.
                using var process = Process.Start(new ProcessStartInfo
                {
                    FileName = curl,
                    Arguments = "--disable --silent --fail --proto =https --write-out %{http_code} " +
                                "--resolve karasevv.com:443:87.236.16.12 " +
                                $"--max-time {TimeoutSeconds} {Url}",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    StandardOutputEncoding = System.Text.Encoding.UTF8
                });
                if (process == null) return null;

                var output = process.StandardOutput.ReadToEndAsync();
                while (!process.HasExited)
                {
                    if (token.IsCancellationRequested)
                    {
                        process.Kill();
                        break;
                    }
                    await Task.Delay(25).ConfigureAwait(false);
                }
                string result = await output.ConfigureAwait(false);
                if (token.IsCancellationRequested || process.ExitCode != 0 ||
                    !result.EndsWith("200", StringComparison.Ordinal)) return null;
                return result.Substring(0, result.Length - 3);
            }
            catch (Exception)
            {
                // На компьютере может отсутствовать curl или действовать запрет на запуск дочерних процессов.
                return null;
            }
        }
#endif

        /// <summary>При включении загружает начальный снимок, если показаний ещё нет, и сразу запрашивает сервер.</summary>
        private void OnEnable()
        {
            if (Data == null)
            {
                if (snapshot != null && TryParse(snapshot.text, out var initial))
                    Data = initial;
                else
                    Error = "Нет корректного снимка";
            }
            Refresh();
        }

        /// <summary>
        /// Каждый кадр проверяет завершение текущего запроса или срок следующего опроса.
        /// Отсчёт по реальному времени позволяет получать данные и на паузе производственного цикла.
        /// </summary>
        private void Update()
        {
            if (!Busy)
            {
                if (Time.realtimeSinceStartupAsDouble - lastStart >= Math.Max(0.1f, interval))
                    Refresh();
                return;
            }

#if UNITY_EDITOR || UNITY_STANDALONE
            if (alternate != null)
            {
                if (!alternate.IsCompleted) return;
                string body = alternate.Status == TaskStatus.RanToCompletion ? alternate.Result : null;
                alternate = null;
                cancellation.Dispose();
                cancellation = null;
                Finish(body, "Сервер недоступен", true);
                return;
            }
#endif

            if (!request.isDone) return;
            using var completed = request;
            request = null;
            if (completed.result == UnityWebRequest.Result.Success && completed.responseCode == 200)
            {
                Finish(completed.downloadHandler.text, "Пустой ответ");
                return;
            }

#if UNITY_EDITOR || UNITY_STANDALONE
            if (completed.result == UnityWebRequest.Result.ConnectionError && IsDnsError(completed.error))
            {
                cancellation = new CancellationTokenSource();
                var token = cancellation.Token;
                // Запускаем резервное получение в фоне, чтобы не задерживать отрисовку кадра.
                alternate = Task.Run(() => FetchWithCurl(token));
                return;
            }
#endif
            Finish(null, completed.responseCode > 0 ? $"Ошибка HTTP {completed.responseCode}" : "Нет связи с сервером");
        }

        /// <summary>Отменяет основной и резервный запросы и освобождает их ресурсы при отключении компонента.</summary>
        private void OnDisable()
        {
            request?.Abort();
            request?.Dispose();
            request = null;
#if UNITY_EDITOR || UNITY_STANDALONE
            cancellation?.Cancel();
            cancellation?.Dispose();
            cancellation = null;
            alternate = null;
#endif
            Busy = false;
            Online = false;
        }

        /// <summary>Фиксирует время завершения опроса. Заменяет снимок и увеличивает счётчик успехов только после проверки JSON.</summary>
        /// <param name="body">Тело ответа либо null при ошибке соединения.</param>
        /// <param name="error">Сообщение для пульта, если запрос завершился с ошибкой.</param>
        /// <param name="alternateDns">Признак получения ответа с резервным разрешением имени сервера.</param>
        private void Finish(string body, string error, bool alternateDns = false)
        {
            LastPoll = DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture);
            Busy = false;
            UsedAlternateDns = alternateDns;
            Online = TryParse(body, out var machine);
            if (!Online)
            {
                Error = string.IsNullOrEmpty(body) ? error : "Некорректные данные";
                return;
            }

            Data = machine;
            HasLiveData = true;
            Successes++;
            Error = "";
        }
    }
}
