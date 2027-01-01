public class ControlFlow {
    public static String classify(Integer value) {
        if (value < 0) {
            return 'negative';
        } else if (value == 0) {
            return 'zero';
        }
        return 'positive';
    }

    public static String label(String code) {
        switch on code {
            when 'A' {
                return 'alpha';
            }
            when 'B' {
                return 'beta';
            }
            when else {
                return 'other';
            }
        }
    }

    public static Integer whileSum(Integer limitValue) {
        Integer total = 0;
        Integer i = 1;
        while (i <= limitValue) {
            total += i;
            i++;
        }
        return total;
    }

    public static Integer doWhileCount(Integer limitValue) {
        Integer count = 0;
        do {
            count++;
        } while (count < limitValue);
        return count;
    }

    public static String ternary(Boolean flag, String yes, String no) {
        return flag ? yes : no;
    }

    public static Integer nested(Integer outerValue, Integer innerValue) {
        Integer total = 0;
        for (Integer i = 0; i < outerValue; i++) {
            for (Integer j = 0; j < innerValue; j++) {
                total++;
            }
        }
        return total;
    }

    public static List<Integer> skipOdds(Integer limitValue) {
        List<Integer> result = new List<Integer>();
        for (Integer i = 0; i < limitValue; i++) {
            if (Math.mod(i, 2) == 1) {
                continue;
            }
            if (i >= 6) {
                break;
            }
            result.add(i);
        }
        return result;
    }

    public static String firstMatch(List<String> values, String prefix) {
        for (String value : values) {
            if (value != null && value.startsWith(prefix)) {
                return value;
            }
        }
        return null;
    }
}
