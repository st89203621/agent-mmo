import com.iohao.mmo.adventure.rules.CombatMath;
import com.iohao.mmo.adventure.rules.GameplayConfig;
import com.iohao.mmo.adventure.rules.LootTable;

import java.lang.reflect.Method;
import java.lang.reflect.Modifier;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.Path;
import java.util.ArrayList;
import java.util.Comparator;
import java.util.List;

/**
 * 规则双端比对（Java 侧）。与 unity-client/Assets/_Game/Editor/RulesDump.cs 用同一 LCG、同一入参池、
 * 每方法固定种子，输出 name|caseIndex|value（double 用 doubleToLongBits），由 tools/Verify-Rules.ps1 逐行比对。
 * 用法：java RulesDump <configDir> <outFile> [casesPerMethod]
 */
public final class RulesDump {

    private static final long SEED = 0x1234567L;
    private static final String[] STRING_POOL = {
            "normal", "elite", "boss", "summon", "chest", "chestDaily", "memory", "chapterFirstClear",
            "dailyQuest", "fish", "herb", "oreVein", "attack", "skill", "ultimate",
            "sharp", "tough", "guard", "keen", "fortune", "angler", "herbalist",
            "atk_t1", "atk_t2", "atk_t3", "def_t1", "def_t2", "def_t3", "agi_t1", "agi_t2", "agi_t3",
            "soup", "cake", "grill", "first_fish", "fish_dex3", "boss_1", "unknown"
    };

    private static long state;

    private RulesDump() {
    }

    public static void main(String[] args) throws Exception {
        Path configDir = Path.of(args[0]);
        Path out = Path.of(args[1]);
        int cases = args.length > 2 ? Integer.parseInt(args[2]) : 200;
        GameplayConfig.loadFromDirectory(configDir);

        List<Method> methods = new ArrayList<>();
        collect(CombatMath.class, methods);
        collect(LootTable.class, methods);
        methods.sort(Comparator.comparing(RulesDump::canonicalName));

        List<String> lines = new ArrayList<>();
        for (Method method : methods) {
            String name = canonicalName(method);
            lines.add("#" + name + "|" + signature(method));
            state = SEED;
            Class<?>[] types = method.getParameterTypes();
            for (int index = 0; index < cases; index++) {
                Object[] values = new Object[types.length];
                for (int p = 0; p < types.length; p++) values[p] = nextArg(types[p]);
                String result;
                try {
                    result = format(method.invoke(null, values));
                } catch (Exception e) {
                    result = "ERR";
                }
                lines.add(name + "|" + index + "|" + result);
            }
        }
        Files.write(out, lines, StandardCharsets.UTF_8);
        System.out.println("rules dump: " + methods.size() + " methods x " + cases + " cases -> " + out);
    }

    private static void collect(Class<?> type, List<Method> target) {
        for (Method method : type.getMethods()) {
            if (!Modifier.isStatic(method.getModifiers()) || !Modifier.isPublic(method.getModifiers())) continue;
            if (!isSupported(method.getReturnType())) continue;
            boolean ok = true;
            for (Class<?> parameter : method.getParameterTypes()) {
                if (!isSupported(parameter)) {
                    ok = false;
                    break;
                }
            }
            if (ok) target.add(method);
        }
    }

    private static boolean isSupported(Class<?> type) {
        return type == int.class || type == double.class || type == boolean.class || type == String.class;
    }

    private static String canonicalName(Method method) {
        String name = method.getName();
        return Character.toUpperCase(name.charAt(0)) + name.substring(1);
    }

    private static String signature(Method method) {
        StringBuilder builder = new StringBuilder();
        for (Class<?> parameter : method.getParameterTypes()) builder.append(typeName(parameter)).append(',');
        return builder.append("->").append(typeName(method.getReturnType())).toString();
    }

    private static String typeName(Class<?> type) {
        if (type == int.class) return "int";
        if (type == double.class) return "double";
        if (type == boolean.class) return "bool";
        return "string";
    }

    private static String format(Object value) {
        if (value instanceof Double d) return Long.toString(Double.doubleToLongBits(d));
        if (value instanceof Boolean b) return b ? "1" : "0";
        return String.valueOf(value);
    }

    private static Object nextArg(Class<?> type) {
        if (type == int.class) return nextIntArg();
        if (type == double.class) return nextDoubleArg();
        if (type == boolean.class) return nextIntRange(0, 1) == 1;
        return STRING_POOL[nextIntRange(0, STRING_POOL.length - 1)];
    }

    private static int nextIntArg() {
        int mode = nextIntRange(0, 3);
        if (mode == 0) return nextIntRange(-5, 130);
        if (mode == 1) return nextIntRange(0, 12);
        if (mode == 2) return nextIntRange(0, 6);
        return nextIntRange(0, 40);
    }

    private static double nextDoubleArg() {
        int mode = nextIntRange(0, 3);
        if (mode == 0) return nextDouble();
        if (mode == 1) return nextDouble() * 4;
        if (mode == 2) return nextDouble() * 3 - 1;
        return nextDouble() * 0.2;
    }

    private static int nextIntRange(int lo, int hi) {
        return lo + (int) (nextDouble() * (hi - lo + 1));
    }

    private static double nextDouble() {
        state = state * 6364136223846793005L + 1442695040888963407L;
        return ((double) (state >>> 11)) / 9007199254740992.0;
    }
}
