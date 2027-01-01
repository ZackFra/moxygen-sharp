@IsTest
private class ProbeSoqlNumericFieldMath {
    @IsTest
    static void check() {
        insert new List<Account>{
            new Account(Name = 'Alpha', Industry = 'Energy', NumberOfEmployees = 10),
            new Account(Name = 'Beta', Industry = 'Energy', NumberOfEmployees = 20),
            new Account(Name = 'Gamma', Industry = 'Banking', NumberOfEmployees = 30)
        };

        Integer total = 0;
        for (Account a : [SELECT NumberOfEmployees FROM Account]) { total += a.NumberOfEmployees; }
        Assert.areEqual(60, total, 'areEqual(60, total)');
    }
}
