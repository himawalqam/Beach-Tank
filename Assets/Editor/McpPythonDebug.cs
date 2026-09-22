using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

public static class McpPythonDebug
{
    [MenuItem("Tools/MCP/Diagnose Python")]
    private static void DiagnosePython()
    {
        Debug.Log("========== MCP Python Diagnose ==========");

        string path = Environment.GetEnvironmentVariable("PATH");
        Debug.Log($"Unity PATH:\n{path}");

        string expectedPython = @"C:\Users\Test\AppData\Local\Programs\Python\Python312\python.exe";
        Debug.Log($"Python312 Exists: {File.Exists(expectedPython)}");

        Debug.Log($"PATH contains Python312: {path != null && path.IndexOf(@"C:\Users\Test\AppData\Local\Programs\Python\Python312", StringComparison.OrdinalIgnoreCase) >= 0}");

        Debug.Log("ProcessStartInfo PATH keys:");
        var psi = new ProcessStartInfo();

        foreach (DictionaryEntry item in psi.EnvironmentVariables)
        {
            string key = item.Key?.ToString();
            if (!string.IsNullOrEmpty(key) && key.Equals("PATH", StringComparison.OrdinalIgnoreCase))
                Debug.Log($"Key = [{key}]\nValue = {item.Value}");
        }

        Run("where", "python.exe");
        Run("where", "python3.exe");
        Run("python.exe", "--version");
        Run(expectedPython, "--version");
        Run("uv.exe", "--version");
        Run("uv.exe", "python find 3.12");

        Debug.Log("========== Diagnose Finished ==========");
    }

    private static void Run(string file, string args)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = file,
                Arguments = args,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            using var process = Process.Start(psi);

            if (process == null)
            {
                Debug.LogError($"{file} {args}\nProcess.Start failed.");
                return;
            }

            string stdout = process.StandardOutput.ReadToEnd();
            string stderr = process.StandardError.ReadToEnd();

            process.WaitForExit();

            Debug.Log(
                $"COMMAND: {file} {args}\n" +
                $"EXIT: {process.ExitCode}\n" +
                $"STDOUT:\n{stdout}\n" +
                $"STDERR:\n{stderr}"
            );
        }
        catch (Exception e)
        {
            Debug.LogError($"COMMAND: {file} {args}\nEXCEPTION:\n{e}");
        }
    }
}