@IsTest
private class CoverageWide23MTest {
    static String code(SObject row) {
        return String.valueOf(Database.insert(row, false).getErrors()[0].getStatusCode());
    }

    @IsTest
    static void earlierChecksWin() {
        Id absent = '001000zzzz00001';
        Assert.areEqual('FIELD_INTEGRITY_EXCEPTION', code(new Contact(AccountId = '003000zzzz00001', Email = 'bad')));
        Assert.areEqual('FIELD_INTEGRITY_EXCEPTION', code(new Event(WhoId = absent)));
        Assert.areEqual('INVALID_EMAIL_ADDRESS', code(new Contact(AccountId = absent, Email = 'bad')));
        Assert.areEqual('STRING_TOO_LONG', code(new Contact(FirstName = 'x'.repeat(300))));
        Assert.areEqual('STRING_TOO_LONG', code(new Account(Name = 'x'.repeat(300), ParentId = absent)));
        Assert.areEqual('INSUFFICIENT_ACCESS_ON_CROSS_REFERENCE_ENTITY', code(new Contact(AccountId = absent)));
        Assert.areEqual('REQUIRED_FIELD_MISSING', code(new Event(WhatId = absent)));
    }
}
