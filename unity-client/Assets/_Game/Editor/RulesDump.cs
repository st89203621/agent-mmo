using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using Lunhui.Rules;
using UnityEngine;

namespace Lunhui.Prototype
{
    /// <summary>
    /// 规则双端比对（C# 侧）。与 tools/rules-dump/RulesDump.java 用同一 LCG、同一入参池、每方法固定种子，
    /// 输出 name|caseIndex|value（double 用 DoubleToInt64Bits），由 tools/Verify-Rules.ps1 逐行比对。
    /// 批处理：-executeMethod Lunhui.Prototype.RulesDump.Run -lunhuiRulesConfig &lt;dir&gt; -lunhuiRulesOut &lt;file&gt; [-lunhuiRulesCases N]
    /// </summary>
    public static class RulesDump
    {
        private const long Seed = 0x1234567L;
        private static readonly string[] StringPool =
        {
            "normal", "elite", "boss", "summon", "chest", "chestDaily", "memory", "chapterFirstClear",
            "dailyQuest", "fish", "herb", "oreVein", "attack", "skill", "ultimate",
            "sharp", "tough", "guard", "keen", "fortune", "angler", "herbalist",
            "atk_t1", "atk_t2", "atk_t3", "def_t1", "def_t2", "def_t3", "agi_t1", "agi_t2", "agi_t3",
            "soup", "cake", "grill", "first_fish", "fish_dex3", "boss_1", "unknown"
        };

        private static long state;

        public static void Run()
        {
            string configDir = ArgValue("-lunhuiRulesConfig");
            string outFile = ArgValue("-lunhuiRulesOut");
            string casesArg = ArgValue("-lunhuiRulesCases");
            int cases = string.IsNullOrEmpty(casesArg) ? 200 : int.Parse(casesArg, CultureInfo.InvariantCulture);
            if (string.IsNullOrEmpty(configDir) || string.IsNullOrEmpty(outFile))
                throw new InvalidOperationException("缺少 -lunhuiRulesConfig / -lunhuiRulesOut");

            GameplayConfig.LoadFromDirectory(configDir);

            var methods = new List<MethodInfo>();
            Collect(typeof(CombatMath), methods);
            Collect(typeof(LootTable), methods);
            methods.Sort((left, right) => string.CompareOrdinal(left.Name, right.Name));

            var lines = new List<string>();
            foreach (MethodInfo method in methods)
            {
                lines.Add("#" + method.Name + "|" + Signature(method));
                state = Seed;
                ParameterInfo[] parameters = method.GetParameters();
                for (int index = 0; index < cases; index++)
                {
                    var values = new object[parameters.Length];
                    for (int p = 0; p < parameters.Length; p++) values[p] = NextArg(parameters[p].ParameterType);
                    string result;
                    try
                    {
                        result = Format(method.Invoke(null, values));
                    }
                    catch (Exception)
                    {
                        result = "ERR";
                    }
                    lines.Add(method.Name + "|" + index + "|" + result);
                }
            }

            Directory.CreateDirectory(Path.GetDirectoryName(outFile));
            File.WriteAllLines(outFile, lines);
            Debug.Log($"rules dump: {methods.Count} methods x {cases} cases -> {outFile}");
        }

        private static void Collect(Type type, List<MethodInfo> target)
        {
            foreach (MethodInfo method in type.GetMethods(BindingFlags.Public | BindingFlags.Static))
            {
                if (!IsSupported(method.ReturnType)) continue;
                bool supported = true;
                foreach (ParameterInfo parameter in method.GetParameters())
                {
                    if (IsSupported(parameter.ParameterType)) continue;
                    supported = false;
                    break;
                }
                if (supported) target.Add(method);
            }
        }

        private static bool IsSupported(Type type)
            => type == typeof(int) || type == typeof(double) || type == typeof(bool) || type == typeof(string);

        private static string Signature(MethodInfo method)
        {
            var builder = new System.Text.StringBuilder();
            foreach (ParameterInfo parameter in method.GetParameters()) builder.Append(TypeName(parameter.ParameterType)).Append(',');
            builder.Append("->").Append(TypeName(method.ReturnType));
            return builder.ToString();
        }

        private static string TypeName(Type type)
        {
            if (type == typeof(int)) return "int";
            if (type == typeof(double)) return "double";
            if (type == typeof(bool)) return "bool";
            return "string";
        }

        private static string Format(object value)
        {
            if (value is double doubleValue) return BitConverter.DoubleToInt64Bits(doubleValue).ToString(CultureInfo.InvariantCulture);
            if (value is bool boolValue) return boolValue ? "1" : "0";
            return Convert.ToString(value, CultureInfo.InvariantCulture);
        }

        private static object NextArg(Type type)
        {
            if (type == typeof(int)) return NextIntArg();
            if (type == typeof(double)) return NextDoubleArg();
            if (type == typeof(bool)) return NextIntRange(0, 1) == 1;
            return StringPool[NextIntRange(0, StringPool.Length - 1)];
        }

        private static int NextIntArg()
        {
            int mode = NextIntRange(0, 3);
            if (mode == 0) return NextIntRange(-5, 130);
            if (mode == 1) return NextIntRange(0, 12);
            if (mode == 2) return NextIntRange(0, 6);
            return NextIntRange(0, 40);
        }

        private static double NextDoubleArg()
        {
            int mode = NextIntRange(0, 3);
            if (mode == 0) return NextDouble();
            if (mode == 1) return NextDouble() * 4;
            if (mode == 2) return NextDouble() * 3 - 1;
            return NextDouble() * 0.2;
        }

        private static int NextIntRange(int lo, int hi) => lo + (int)(NextDouble() * (hi - lo + 1));

        private static double NextDouble()
        {
            unchecked
            {
                state = state * 6364136223846793005L + 1442695040888963407L;
            }
            return ((double)((ulong)state >> 11)) / 9007199254740992.0;
        }

        private static string ArgValue(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int index = 0; index < args.Length - 1; index++)
                if (string.Equals(args[index], name, StringComparison.Ordinal)) return args[index + 1];
            return null;
        }
    }
}
