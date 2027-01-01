@IsTest
private class ProbeDmlPartial {
    @IsTest
    static void check() {
        List<Database.SaveResult> r = Database.insert(new List<Account>{new Account(Name = 'A'), new Account()}, false);
        Assert.isTrue(r[0].isSuccess(), 'isTrue(r[0].isSuccess())');
        Assert.isFalse(r[1].isSuccess(), 'isFalse(r[1].isSuccess())');
        Assert.areEqual(StatusCode.REQUIRED_FIELD_MISSING, r[1].getErrors()[0].getStatusCode(), 'areEqual(StatusCode.REQUIRED_FIELD_MISSING, r[1].getErrors()[0].getStatusCode())');
    }
}
