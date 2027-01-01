public class ExceptionDesk {
    public class DeskException extends Exception {
    }

    public static String requireName(String name) {
        if (String.isBlank(name)) {
            throw new DeskException('Name is required');
        }
        return name;
    }

    public static Integer parseCount(String value) {
        try {
            return Integer.valueOf(value);
        } catch (Exception e) {
            throw new DeskException('Count is invalid');
        }
    }

    public static String messageOf(Exception error) {
        return error.getMessage();
    }

    public static String castString(Object value) {
        return (String) value;
    }
}
