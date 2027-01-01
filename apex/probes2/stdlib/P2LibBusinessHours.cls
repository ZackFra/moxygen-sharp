@IsTest
private class P2LibBusinessHours {
    @IsTest
    static void check() {
        Assert.isNotNull([SELECT Id FROM BusinessHours WHERE IsDefault = true LIMIT 1].Id, '[SELECT Id FROM BusinessHours WHERE IsDefault = true LIMIT 1].Id');
    }
}
