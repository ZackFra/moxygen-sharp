public class JsonDates {
    public static String encode(Map<String, Object> values) {
        return JSON.serialize(values);
    }

    public static Map<String, Object> decode(String payload) {
        return (Map<String, Object>) JSON.deserializeUntyped(payload);
    }

    public static Date parseDate(String value) {
        return Date.valueOf(value);
    }

    public static Date shift(Date value, Integer days) {
        return value.addDays(days);
    }

    public static Integer daysBetween(Date startDate, Date endDate) {
        return startDate.daysBetween(endDate);
    }

    public static Datetime stamp(Date value) {
        return Datetime.newInstance(value, Time.newInstance(8, 30, 0, 0));
    }

    public static Boolean sameDay(Date left, Date right) {
        return left.isSameDay(right);
    }
}
