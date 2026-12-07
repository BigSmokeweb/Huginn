using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading;

namespace HuginnLauncher
{
    internal static class Program
    {
        private const string ComposeRelPath = @"docker\single-process\docker-compose.yml";
        private const string FallbackProjectDir = @"e:\Huginn";
        private const string AppUrl = "http://localhost:3000";

        private static int Main()
        {
            Console.Title = "Huginn Launcher";
            Console.WriteLine("=== Huginn One-Click Launcher ===");
            Console.WriteLine();

            string projectDir = ResolveProjectDir();
            if (projectDir == null)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("ERROR: Could not find '" + ComposeRelPath + "'.");
                Console.WriteLine("Place StartHuginn.exe in the Huginn project folder (e.g. " + FallbackProjectDir + ").");
                Console.ResetColor();
                Pause();
                return 1;
            }

            Console.WriteLine("Project folder: " + projectDir);

            if (!EnsureDockerRunning())
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("ERROR: Docker Desktop did not become ready in time.");
                Console.ResetColor();
                Pause();
                return 1;
            }

            Console.WriteLine();
            Console.WriteLine("Starting Huginn containers...");
            string composeOutput;
            int composeExit = RunCommand(
                "docker",
                "compose -f \"" + ComposeRelPath + "\" up -d",
                projectDir,
                true,
                out composeOutput
            );

            if (composeExit != 0)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("ERROR: 'docker compose up -d' failed with exit code " + composeExit + ".");
                Console.ResetColor();
                Pause();
                return composeExit;
            }

            Console.WriteLine();
            Console.Write("Waiting for Huginn web server at " + AppUrl + " ");
            if (!WaitForHttpReady(AppUrl, timeoutSeconds: 120))
            {
                Console.WriteLine();
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine("Huginn is taking longer than expected to respond. Check logs with:");
                Console.WriteLine("  docker compose -f " + ComposeRelPath + " logs -f web");
                Console.ResetColor();
                Pause();
                return 1;
            }

            Console.WriteLine(" READY!");
            PrintSeededPasswordIfPresent(projectDir);

            Console.WriteLine("Opening " + AppUrl + " in your browser...");
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = AppUrl,
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                Console.WriteLine("Could not open browser automatically: " + ex.Message);
                Console.WriteLine("Open manually: " + AppUrl);
            }

            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine();
            Console.WriteLine("Huginn is running at " + AppUrl);
            Console.ResetColor();
            Pause();
            return 0;
        }

        private static string ResolveProjectDir()
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\', '/');
            if (File.Exists(Path.Combine(baseDir, ComposeRelPath)))
            {
                return baseDir;
            }

            if (File.Exists(Path.Combine(FallbackProjectDir, ComposeRelPath)))
            {
                return FallbackProjectDir;
            }

            return null;
        }

        private static bool EnsureDockerRunning()
        {
            if (IsDockerReady())
            {
                Console.WriteLine("Docker is already running.");
                return true;
            }

            string dockerExe = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                @"Docker\Docker\Docker Desktop.exe"
            );

            if (!File.Exists(dockerExe))
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine("ERROR: Docker Desktop not found at: " + dockerExe);
                Console.ResetColor();
                return false;
            }

            Console.Write("Starting Docker Desktop");
            Process.Start(new ProcessStartInfo
            {
                FileName = dockerExe,
                UseShellExecute = true
            });

            for (int i = 0; i < 45; i++)
            {
                Thread.Sleep(2000);
                Console.Write(".");
                if (IsDockerReady())
                {
                    Console.WriteLine(" READY!");
                    return true;
                }
            }

            Console.WriteLine();
            return false;
        }

        private static bool IsDockerReady()
        {
            string output;
            int exit = RunCommand("docker", "info --format \"{{.ServerVersion}}\"", null, false, out output);
            return exit == 0 && !string.IsNullOrWhiteSpace(output);
        }

        private static bool WaitForHttpReady(string url, int timeoutSeconds)
        {
            DateTime deadline = DateTime.UtcNow.AddSeconds(timeoutSeconds);
            while (DateTime.UtcNow < deadline)
            {
                try
                {
                    var req = (HttpWebRequest)WebRequest.Create(url);
                    req.Method = "GET";
                    req.Timeout = 3000;
                    req.AllowAutoRedirect = true;
                    using (var resp = (HttpWebResponse)req.GetResponse())
                    {
                        int code = (int)resp.StatusCode;
                        if (code >= 200 && code < 400)
                        {
                            return true;
                        }
                    }
                }
                catch
                {
                    // Server still booting
                }

                Console.Write(".");
                Thread.Sleep(2000);
            }

            return false;
        }

        private static void PrintSeededPasswordIfPresent(string projectDir)
        {
            string logs;
            int exit = RunCommand(
                "docker",
                "compose -f \"" + ComposeRelPath + "\" logs --tail 60 web",
                projectDir,
                false,
                out logs
            );

            if (exit == 0 && !string.IsNullOrEmpty(logs))
            {
                Match m = Regex.Match(logs, @"Created the admin user 'admin' with a generated password:\s*(\S+)");
                if (m.Success)
                {
                    Console.ForegroundColor = ConsoleColor.Cyan;
                    Console.WriteLine();
                    Console.WriteLine("Admin Login -> Username: admin | Password: " + m.Groups[1].Value);
                    Console.ResetColor();
                }
            }
        }

        private static int RunCommand(string fileName, string arguments, string workingDir, bool streamOutput, out string capturedOutput)
        {
            var psi = new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = arguments,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = !streamOutput
            };

            if (!string.IsNullOrEmpty(workingDir))
            {
                psi.WorkingDirectory = workingDir;
            }

            using (var proc = new Process { StartInfo = psi })
            {
                var sb = new System.Text.StringBuilder();
                proc.OutputDataReceived += (s, e) =>
                {
                    if (e.Data != null)
                    {
                        sb.AppendLine(e.Data);
                        if (streamOutput) Console.WriteLine(e.Data);
                    }
                };
                proc.ErrorDataReceived += (s, e) =>
                {
                    if (e.Data != null)
                    {
                        sb.AppendLine(e.Data);
                        if (streamOutput) Console.WriteLine(e.Data);
                    }
                };

                proc.Start();
                proc.BeginOutputReadLine();
                proc.BeginErrorReadLine();
                proc.WaitForExit();
                capturedOutput = sb.ToString();
                return proc.ExitCode;
            }
        }

        private static void Pause()
        {
            Console.WriteLine();
            Console.WriteLine("Press any key to close this window...");
            try
            {
                Console.ReadKey(intercept: true);
            }
            catch
            {
                // Ignore when stdin is redirected
            }
        }
    }
}
