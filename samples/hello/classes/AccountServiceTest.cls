@isTest
public class AccountServiceTest {
    @isTest
    public static void testCreateAcme() {
        Test.startTest();
        String name = AccountService.createAcme();
        Test.stopTest();

        System.assertEquals('Acme', name);

        List<Account> rows = [SELECT Id, Name FROM Account WHERE Name = 'Acme'];
        System.assertEquals(1, rows.size());
        System.assertEquals('Acme', rows[0].Name);
        System.assertNotEquals(null, rows[0].Id);
    }

    @isTest
    public static void testCountAccounts() {
        Test.startTest();
        Integer count = AccountService.countAccounts();
        Test.stopTest();
        System.debug('count: ' + count);
        System.assertEquals(1, count);
    }
}
