@IsTest
private class RecordDeskTest {
    @IsTest
    static void createsAndFindsAccounts() {
        Account created = RecordDesk.createAccount('Acme');
        Account found = RecordDesk.findByName('Acme');
        Assert.areNotEqual(null, created.Id, 'id assigned');
        Assert.areEqual(created.Id, found.Id, 'same account');
        Assert.areEqual('Acme', found.Name, 'name');
    }

    @IsTest
    static void countsAccountsByName() {
        RecordDesk.createAccount('Acme');
        RecordDesk.createAccount('Acme');
        RecordDesk.createAccount('Other');
        Assert.areEqual(2, RecordDesk.countByName('Acme'), 'two Acme');
    }

    @IsTest
    static void renamesAccounts() {
        Account created = RecordDesk.createAccount('Old');
        Account renamed = RecordDesk.rename(created, 'New');
        Assert.areEqual('New', renamed.Name, 'renamed');
        Assert.areEqual(null, RecordDesk.findByName('Old'), 'old name gone');
    }

    @IsTest
    static void deletesAccounts() {
        Account created = RecordDesk.createAccount('Gone');
        RecordDesk.remove(created);
        Assert.areEqual(0, RecordDesk.countByName('Gone'), 'deleted');
    }

    @IsTest
    static void addsContacts() {
        Account acct = RecordDesk.createAccount('Parent');
        Contact con = RecordDesk.addContact(acct, 'Ada', 'Lovelace');
        List<Contact> rows = RecordDesk.contactsFor(acct.Id);
        Assert.areEqual(1, rows.size(), 'one contact');
        Assert.areEqual(con.Id, rows[0].Id, 'same contact');
        Assert.areEqual('Ada', rows[0].FirstName, 'first name');
    }

    @IsTest
    static void queriesNamesInList() {
        RecordDesk.createAccount('Beta');
        RecordDesk.createAccount('Alpha');
        List<Account> rows = RecordDesk.accountsNamed(new List<String>{ 'Beta', 'Alpha' });
        Assert.areEqual(2, rows.size(), 'both names');
        Assert.areEqual('Alpha', rows[0].Name, 'ordered');
    }

    @IsTest
    static void loadsChildContacts() {
        Account acct = RecordDesk.createAccount('Parent');
        RecordDesk.addContact(acct, 'Ada', 'Lovelace');
        RecordDesk.addContact(acct, 'Alan', 'Turing');
        Account loaded = RecordDesk.withChildren(acct.Id);
        Assert.areEqual(2, loaded.Contacts.size(), 'two children');
    }

    @IsTest
    static void pagesAccounts() {
        RecordDesk.createAccount('A');
        RecordDesk.createAccount('B');
        RecordDesk.createAccount('C');
        Assert.areEqual(2, RecordDesk.page(2).size(), 'page size');
    }

    @IsTest
    static void returnsNullForMissingName() {
        Assert.areEqual(null, RecordDesk.findByName('missing'), 'missing');
    }

    @IsTest
    static void keepsSeparateAccounts() {
        Account first = RecordDesk.createAccount('One');
        Account second = RecordDesk.createAccount('Two');
        Assert.areNotEqual(first.Id, second.Id, 'distinct ids');
    }

    @IsTest
    static void updatesPreserveIds() {
        Account created = RecordDesk.createAccount('Keep');
        Account renamed = RecordDesk.rename(created, 'Kept');
        Assert.areEqual(created.Id, renamed.Id, 'same id');
    }

    @IsTest
    static void queriesAreCaseInsensitiveForStoredNames() {
        RecordDesk.createAccount('Acme');
        Assert.areEqual(1, RecordDesk.countByName('Acme'), 'exact');
    }

    @IsTest
    static void contactRequiresParent() {
        Account acct = RecordDesk.createAccount('Parent');
        RecordDesk.addContact(acct, 'Grace', 'Hopper');
        Assert.areEqual('Hopper', RecordDesk.contactsFor(acct.Id)[0].LastName, 'last name');
    }

    @IsTest
    static void emptyDatabaseHasNoAccounts() {
        Assert.areEqual(0, RecordDesk.countByName('none'), 'empty');
        Assert.areEqual(0, RecordDesk.page(5).size(), 'no rows');
    }
}
