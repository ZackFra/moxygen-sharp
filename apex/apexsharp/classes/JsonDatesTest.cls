@IsTest
private class JsonDatesTest {
    @IsTest
    static void roundTripsMaps() {
        Map<String, Object> values = new Map<String, Object>{ 'name' => 'Acme', 'count' => 2 };
        Map<String, Object> decoded = JsonDates.decode(JsonDates.encode(values));
        Assert.areEqual('Acme', decoded.get('name'), 'name');
        Assert.areEqual(2, decoded.get('count'), 'count');
    }

    @IsTest
    static void parsesDates() {
        Date value = JsonDates.parseDate('2024-01-15');
        Assert.areEqual(2024, value.year(), 'year');
        Assert.areEqual(1, value.month(), 'month');
        Assert.areEqual(15, value.day(), 'day');
    }

    @IsTest
    static void shiftsDates() {
        Date value = JsonDates.shift(Date.newInstance(2024, 1, 31), 1);
        Assert.areEqual(Date.newInstance(2024, 2, 1), value, 'next day');
    }

    @IsTest
    static void measuresDaysBetween() {
        Assert.areEqual(3, JsonDates.daysBetween(Date.newInstance(2024, 1, 1), Date.newInstance(2024, 1, 4)), 'three days');
    }

    @IsTest
    static void stampsDatetime() {
        Datetime stamp = JsonDates.stamp(Date.newInstance(2024, 5, 6));
        Assert.areEqual(2024, stamp.year(), 'year');
        Assert.areEqual(5, stamp.month(), 'month');
        Assert.areEqual(6, stamp.day(), 'day');
    }

    @IsTest
    static void comparesSameDays() {
        Date left = Date.newInstance(2024, 3, 4);
        Assert.isTrue(JsonDates.sameDay(left, Date.newInstance(2024, 3, 4)), 'same');
        Assert.isFalse(JsonDates.sameDay(left, Date.newInstance(2024, 3, 5)), 'different');
    }

    @IsTest
    static void addsMonths() {
        Date value = Date.newInstance(2024, 1, 31).addMonths(1);
        Assert.areEqual(2, value.month(), 'february');
    }

    @IsTest
    static void formatsDates() {
        Assert.areEqual('2024-07-08', Date.newInstance(2024, 7, 8).format(), 'format');
    }

    @IsTest
    static void comparesDateOrder() {
        Date earlier = Date.newInstance(2024, 1, 1);
        Date later = Date.newInstance(2024, 1, 2);
        Assert.isTrue(earlier < later, 'before');
        Assert.areNotEqual(earlier, later, 'not equal');
    }

    @IsTest
    static void serializesNestedValues() {
        String payload = JsonDates.encode(new Map<String, Object>{ 'ok' => true });
        Assert.isTrue(payload.contains('ok'), 'payload has key');
    }
}
