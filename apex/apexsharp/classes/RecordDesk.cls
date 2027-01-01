public class RecordDesk {
    public static Account createAccount(String name) {
        Account acct = new Account(Name = name);
        insert acct;
        return acct;
    }

    public static Account findByName(String name) {
        List<Account> rows = [SELECT Id, Name FROM Account WHERE Name = :name];
        return rows.isEmpty() ? null : rows[0];
    }

    public static Integer countByName(String name) {
        return [SELECT COUNT() FROM Account WHERE Name = :name];
    }

    public static Account rename(Account acct, String name) {
        acct.Name = name;
        update acct;
        return findByName(name);
    }

    public static void remove(Account acct) {
        delete acct;
    }

    public static Contact addContact(Account acct, String firstName, String lastName) {
        Contact con = new Contact(FirstName = firstName, LastName = lastName, AccountId = acct.Id);
        insert con;
        return con;
    }

    public static List<Contact> contactsFor(Id accountId) {
        return [SELECT Id, FirstName, LastName, AccountId FROM Contact WHERE AccountId = :accountId];
    }

    public static List<Account> accountsNamed(List<String> names) {
        return [SELECT Id, Name FROM Account WHERE Name IN :names ORDER BY Name];
    }

    public static Account withChildren(Id accountId) {
        return [
            SELECT Id, Name, (SELECT Id, LastName FROM Contacts)
            FROM Account
            WHERE Id = :accountId
        ];
    }

    public static List<Account> page(Integer pageSize) {
        return [SELECT Id, Name FROM Account ORDER BY Name LIMIT :pageSize];
    }
}
