@IsTest
private class P2TstPricebook {
    @IsTest
    static void check() {
        Id pb = Test.getStandardPricebookId();
        Assert.isNotNull(pb, 'pb');
        Product2 p = new Product2(Name = 'p', IsActive = true);
        insert p;
        insert new PricebookEntry(Pricebook2Id = pb, Product2Id = p.Id, UnitPrice = 10, IsActive = true);
        Assert.areEqual(10, [SELECT UnitPrice FROM PricebookEntry WHERE Product2Id = :p.Id].UnitPrice, '10 ;; [SELECT UnitPrice FROM PricebookEntry WHERE Product2Id = :p.Id].UnitPrice');
    }
}
