@IsTest
private class P2SoqlPolyWho {
    @IsTest
    static void check() {
        Contact c = new Contact(LastName = 'Zed', Title = 'Q');
        insert c;
        insert new Task(Subject = 's', WhoId = c.Id);
        Task t = [SELECT TYPEOF Who WHEN Contact THEN Title END FROM Task];
        Assert.areEqual('Q', ((Contact) t.Who).Title, '\'Q\' ;; ((Contact) t.Who).Title');
    }
}
