using System;
using Renci.SshNet;

class Program {
    static void Main(string[] args) {
        const string host = "192.168.21.230";
        const string user = "kztek";
        const string pass = "123456";

        using var ssh = new SshClient(host, user, pass);
        ssh.Connect();

        if (args.Length > 0 && args[0] == "start") {
            // Khởi chạy monitor chạy ngầm 120s
            ssh.RunCommand("nohup /tmp/monitor_benchmark.sh >/tmp/monitor.log 2>&1 &");
            Console.WriteLine("MONITOR_STARTED");
        } else if (args.Length > 0 && args[0] == "collect") {
            var ps = ssh.CreateCommand("ps -eo pid,user,%cpu,%mem,vsz,rss,comm | grep -i ZcuAgent").Execute();
            Console.WriteLine("=== ZCU AGENT PROCESS STATS ===");
            Console.WriteLine(ps);

            var topFull = ssh.CreateCommand("top -b -n 1 | head -n 12").Execute();
            Console.WriteLine("=== SYSTEM TOP ===");
            Console.WriteLine(topFull);

            var meminfo = ssh.CreateCommand("free -m").Execute();
            Console.WriteLine("=== FREE MEMORY (MB) ===");
            Console.WriteLine(meminfo);

            var netRecvSend = ssh.CreateCommand("ss -s").Execute();
            Console.WriteLine("=== SOCKET STATS ===");
            Console.WriteLine(netRecvSend);

            var perfLogs = ssh.CreateCommand("journalctl --user -u ipgs-remote-agent.service -n 35 --no-pager").Execute();
            Console.WriteLine("=== RECENT PERF LOGS ===");
            Console.WriteLine(perfLogs);
        } else {
            Console.WriteLine("Usage: dotnet run -- start | collect");
        }
    }
}
