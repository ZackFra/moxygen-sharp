@IsTest
private class ProbeJsonDate {
    @IsTest
    static void check() {
        Assert.areEqual('"2024-01-02"', JSON.serialize(Date.newInstance(2024, 1, 2)), 'areEqual(\'"2024-01-02"\', JSON.serialize(Date.newInstance(2024, 1, 2)))');
    }
}
