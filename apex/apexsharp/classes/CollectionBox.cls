public class CollectionBox {
    public static List<String> copy(List<String> values) {
        return new List<String>(values);
    }

    public static Integer size(List<String> values) {
        return values.size();
    }

    public static String first(List<String> values) {
        return values.isEmpty() ? null : values[0];
    }

    public static String last(List<String> values) {
        return values.isEmpty() ? null : values[values.size() - 1];
    }

    public static List<String> sorted(List<String> values) {
        List<String> copy = new List<String>(values);
        copy.sort();
        return copy;
    }

    public static Set<String> unique(List<String> values) {
        return new Set<String>(values);
    }

    public static Map<String, Integer> counts(List<String> values) {
        Map<String, Integer> result = new Map<String, Integer>();
        for (String value : values) {
            Integer current = result.containsKey(value) ? result.get(value) : 0;
            result.put(value, current + 1);
        }
        return result;
    }

    public static List<String> keys(Map<String, Integer> values) {
        List<String> result = new List<String>(values.keySet());
        result.sort();
        return result;
    }

    public static Integer lookup(Map<String, Integer> values, String key) {
        if (!values.containsKey(key)) {
            return null;
        }
        return values.get(key);
    }

    public static Boolean hasKey(Map<String, Integer> values, String key) {
        return values.containsKey(key);
    }

    public static List<Integer> range(Integer startValue, Integer endValue) {
        List<Integer> result = new List<Integer>();
        for (Integer i = startValue; i < endValue; i++) {
            result.add(i);
        }
        return result;
    }

    public static List<String> reverse(List<String> values) {
        List<String> result = new List<String>();
        for (Integer i = values.size() - 1; i >= 0; i--) {
            result.add(values[i]);
        }
        return result;
    }
}
