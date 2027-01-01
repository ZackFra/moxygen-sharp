@IsTest
private class ProbeSchemaDescribeSObjects {
    @IsTest
    static void check() {
        List<Schema.DescribeSObjectResult> d = Schema.describeSObjects(new List<String>{'Contact'});
        Assert.areEqual('003', d[0].getKeyPrefix(), 'areEqual(\'003\', d[0].getKeyPrefix())');
    }
}
