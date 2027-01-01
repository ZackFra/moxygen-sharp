@IsTest
private class P2JsonDateTimeOffset {
    @IsTest
    static void check() {
        Assert.areEqual(Datetime.newInstanceGmt(2024, 3, 5, 4, 0, 0), (Datetime) JSON.deserialize('"2024-03-05T06:00:00+02:00"', Datetime.class), 'Datetime.newInstanceGmt(2024, 3, 5, 4, 0, 0) ;; (Datetime) JSON.deserialize(\'"2024-03-05T06:00:00+02:00"\', Datetime.class)');
    }
}
