@IsTest
private class P2JsonTime {
    @IsTest
    static void check() {
        Time t = Time.newInstance(1, 2, 3, 4);
        Assert.areEqual(t, (Time) JSON.deserialize(JSON.serialize(t), Time.class), 't ;; (Time) JSON.deserialize(JSON.serialize(t), Time.class)');
    }
}
