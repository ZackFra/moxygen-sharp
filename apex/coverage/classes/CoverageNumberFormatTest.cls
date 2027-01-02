@IsTest
private class CoverageNumberFormatTest {
    @IsTest
    static void groupsAndRounds() {
        Integer i = 1234567;
        Long l = -9876543210L;
        Double w = 12345.6789;
        Double x = 2000;
        Assert.areEqual('1,234,567', i.format());
        Assert.areEqual('-9,876,543,210', l.format());
        Assert.areEqual('12,345.679', w.format());
        Assert.areEqual('2,000', x.format());
        Assert.areEqual('100,000', Math.pow(10, 5).format());
        Assert.areEqual('1,234.5', Decimal.valueOf('1234.50').format());
        Assert.areEqual('1.234', Decimal.valueOf('1.2345').format());
        Assert.areEqual('1.234', Decimal.valueOf('1.2335').format());
        Assert.areEqual('5', Decimal.valueOf('5.00').format());
        Assert.areEqual('-0', Decimal.valueOf('-0.0001').format());
    }

    @IsTest
    static void followsUserLocale() {
        Map<String, String> expected = new Map<String, String>{
            'de_DE' => '-1.234.567,891',
            'en_IN' => '-12,34,567.891',
            'ja_JP' => '-1,234,567.891'
        };
        Decimal d = -1234567.891;
        for (String locale : expected.keySet()) {
            User u = new User(LastName = 'n', Alias = 'n', Email = 'n@example.com', Username = locale + '.fmt@example.com',
                TimeZoneSidKey = 'GMT', LocaleSidKey = locale, EmailEncodingKey = 'UTF-8', LanguageLocaleKey = 'en_US', ProfileId = UserInfo.getProfileId());
            insert u;
            System.runAs(u) {
                Assert.areEqual(expected.get(locale), d.format(), locale);
            }
        }
    }
}
