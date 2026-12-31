public class AccountService {
    public static String createAcme() {
        Account acct = new Account();
        acct.Name = 'Acme';
        insert acct;
        List<Account> rows = [SELECT Id, Name FROM Account WHERE Name = 'Acme'];
        return rows[0].Name;
    }

    public static Integer countAccounts() {
        Account acct = new Account();
        acct.Name = 'Acme';
        insert acct;
        return [SELECT COUNT() FROM Account WHERE Name = 'Acme'];
    }
}
