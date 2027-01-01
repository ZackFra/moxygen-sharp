@IsTest
private class P2ObjAutoNumber {
    @IsTest
    static void check() {
        insert new Tick__c(Req__c = 'r');
        Tick__c t = [SELECT Name, Seq__c FROM Tick__c];
        Assert.isTrue(Pattern.matches('T-\\d{4,}', t.Name), 'Pattern.matches(\'T-\\\\d{4,}\', t.Name)');
        Assert.isTrue(Pattern.matches('S\\d{3,}', t.Seq__c), 'Pattern.matches(\'S\\\\d{3,}\', t.Seq__c)');
    }
}
