public class TextUtil {
    public static String shout(String value) {
        return value == null ? null : value.toUpperCase();
    }

    public static String whisper(String value) {
        return value == null ? null : value.toLowerCase();
    }

    public static String trimToNull(String value) {
        if (String.isBlank(value)) {
            return null;
        }
        return value.trim();
    }

    public static Boolean containsIgnoreCase(String value, String token) {
        return value != null && token != null && value.toLowerCase().contains(token.toLowerCase());
    }

    public static String before(String value, String token) {
        return value.substringBefore(token);
    }

    public static String after(String value, String token) {
        return value.substringAfter(token);
    }

    public static List<String> splitCsv(String value) {
        return value.split(',');
    }

    public static String join(List<String> values, String separator) {
        return String.join(values, separator);
    }

    public static String replaceToken(String value, String token, String replacement) {
        return value.replace(token, replacement);
    }

    public static String left(String value, Integer length) {
        return value.left(length);
    }

    public static String right(String value, Integer length) {
        return value.right(length);
    }

    public static String take(String value, Integer startIndex, Integer endIndex) {
        return value.substring(startIndex, endIndex);
    }
}
