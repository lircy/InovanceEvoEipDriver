using System;
using System.Collections.Generic;
using INOVANCE_EVO_EIP;

namespace TestInovanceEvoEipDriver.Console
{
    /// <summary>
    /// 汇川 EVO 驱动控制台演示：连接 → 加载离线符号表 → 浏览抽样 → 读抽样 → 断开。
    /// 只读演示，不写 PLC；写用法见 Main 末尾注释。
    ///
    /// 用法:
    ///   TestInovanceEvoEipDriver.Console.exe &lt;host&gt; &lt;symbolXml&gt; [port=44818]
    /// 说明:
    ///   EVO 无在线符号表上传服务，符号树须从 iFA Evolution 导出的
    ///   Symbolconfiguration XML 离线加载（symbolXml 为必填）。
    /// </summary>
    static class Program
    {
        static int Main(string[] args)
        {
            if (args.Length < 2)
            {
                System.Console.WriteLine("用法: TestInovanceEvoEipDriver.Console.exe <host> <symbolXml> [port=44818]");
                System.Console.WriteLine("示例: TestInovanceEvoEipDriver.Console.exe 192.168.0.1 plc.PLC1.Application.xml");
                return 0;
            }
            string host = args[0];
            string symbolXml = args[1];
            int port = args.Length > 2 ? int.Parse(args[2]) : 44818;

            var driver = new InovanceEvoEipDriver();
            try
            {
                // 1. 离线符号表（EVO 符号树唯一来源）
                if (!driver.LoadSymbolsFromFile(symbolXml))
                {
                    System.Console.WriteLine("符号表加载失败（详见驱动日志）: " + symbolXml);
                    return 1;
                }
                System.Console.WriteLine("离线符号表已加载: " + symbolXml);

                // 2. 连接 PLC
                if (!driver.Connect(host, port))
                {
                    System.Console.WriteLine("连接失败: " + host + ":" + port);
                    return 1;
                }
                System.Console.WriteLine("已连接 " + host + ":" + port);

                // 3. 浏览顶层符号组
                List<SymbolNode> groups = driver.Browse(null);
                System.Console.WriteLine("顶层符号组: " + groups.Count + " 个");
                for (int i = 0; i < groups.Count && i < 5; i++)
                    System.Console.WriteLine("  " + groups[i].Name + "  (" + groups[i].Datatype + ")");

                // 4. 读抽样：取前 8 个可读原子叶节点
                List<SymbolNode> leaves = driver.LoadAllSymbolicInfo();
                var names = new List<string>();
                foreach (SymbolNode leaf in leaves)
                {
                    if (names.Count >= 8) break;
                    if (leaf.IsContainer) continue;
                    if (leaf.Access == AccessRight.WriteOnly || leaf.Access == AccessRight.None) continue;
                    if (leaf.Datatype == VarType.UNDEFINED || leaf.Datatype == VarType.STRUCT ||
                        leaf.Datatype == VarType.ARRAY || leaf.Datatype == VarType.ROOT) continue;
                    names.Add(leaf.SymbolPath);
                }
                if (names.Count == 0)
                {
                    System.Console.WriteLine("无可读叶节点可供抽样。");
                    return 0;
                }
                List<PValue> values;
                if (driver.Read(names, out values))
                {
                    System.Console.WriteLine("读抽样 " + names.Count + " 个:");
                    for (int i = 0; i < names.Count; i++)
                        System.Console.WriteLine("  " + names[i] + " = " + values[i]);
                }
                else
                {
                    System.Console.WriteLine("读失败: " + driver.LastErrorText);
                }

                // 5. 写用法示例（默认不执行，避免改动用户 PLC）:
                //   driver.Write("Application.GVL_Example.Start", PValue.Create(VarType.BOOL, true));
                //   driver.Write("Application.GVL_Example.Speed", PValue.Create(VarType.REAL, 12.5));
                return 0;
            }
            finally
            {
                driver.Disconnect();   // 幂等；Dispose() 亦等价（释放链路、保留符号树）
            }
        }
    }
}