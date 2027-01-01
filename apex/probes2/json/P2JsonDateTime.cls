@IsTest
private class P2JsonDateTime {
    @IsTest
    static void check() {
        Datetime dt = Datetime.newInstanceGmt(2024, 3, 5, 6, 7, 8);
        Assert.areEqual('"2024-03-05T06:07:08.000Z"', JSON.serialize(dt), '\'"2024-03-05T06:07:08.000Z"\' ;; JSON.serialize(dt)');
        Assert.areEqual(dt, (Datetime) JSON.deserialize('"2024-03-05T06:07:08.000Z"', Datetime.class), 'dt ;; (Datetime) JSON.deserialize(\'"2024-03-05T06:07:08.000Z"\', Datetime.class)');
    }
}
