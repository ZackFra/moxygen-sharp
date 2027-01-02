@IsTest
private class CoveragePageReferenceTest {
    @IsTest
    static void parsesAndRebuildsQueryParameters() {
        PageReference ref1 = new PageReference('/apex/Home?Id=123&q=hello%20world+again&my%20key=a%26b#top');
        Assert.areEqual('/apex/Home?Id=123&my+key=a%26b&q=hello+world+again#top', ref1.getUrl(), 'normalized url');
        Map<String, String> params = ref1.getParameters();
        Assert.areEqual('123', params.get('id'), 'case-insensitive key');
        Assert.isTrue(params.containsKey('ID'), 'case-insensitive containsKey');
        Assert.areEqual('hello world again', params.get('q'), 'decoded value');
        Assert.areEqual('a&b', params.get('my key'), 'decoded key');
        Assert.areEqual('top', ref1.getAnchor(), 'parsed anchor');

        params.put('extra', 'x y');
        params.remove('q');
        String url = ref1.getUrl();
        Assert.isTrue(url.contains('extra=x+y'), 'added parameter in url');
        Assert.isFalse(url.contains('q='), 'removed parameter gone');
        Assert.isTrue(url.endsWith('#top'), 'anchor kept');
        Assert.areEqual('a&b', new PageReference(url).getParameters().get('my key'), 'round trip');

        PageReference plain = new PageReference('/apex/Home');
        plain.getParameters().put('id', '42');
        Assert.areEqual('/apex/Home?id=42', plain.getUrl(), 'first parameter');
        plain.getParameters().clear();
        Assert.areEqual('/apex/Home', plain.getUrl(), 'cleared parameters');
    }

    @IsTest
    static void redirectAnchorHeadersAndContent() {
        PageReference pageRef = new PageReference('/apex/Home');
        Assert.isFalse(pageRef.getRedirect(), 'redirect default');
        Assert.isTrue(pageRef.setRedirect(true).getRedirect(), 'redirect set');
        Assert.isNull(pageRef.getAnchor(), 'anchor default');
        pageRef.setAnchor('section');
        Assert.areEqual('section', pageRef.getAnchor(), 'anchor set');
        Assert.areEqual('/apex/Home#section', pageRef.getUrl(), 'anchor in url');
        pageRef.getHeaders().put('content-disposition', 'inline');
        Assert.areEqual('inline', pageRef.getHeaders().get('content-disposition'), 'header stored');
        Assert.isTrue(pageRef.getContentAsPDF().size() > 0, 'pdf content');
    }

    @IsTest
    static void pageReferencesAreFresh() {
        PageReference one = Page.Home;
        one.getParameters().put('id', '1');
        one.setRedirect(true);
        PageReference two = Page.Home;
        Assert.areEqual(0, two.getParameters().size(), 'fresh parameters');
        Assert.isFalse(two.getRedirect(), 'fresh redirect');
        Test.setCurrentPage(one);
        Assert.areEqual('1', ApexPages.currentPage().getParameters().get('id'), 'current page');
    }

    @IsTest
    static void cookiesKeepTheirAttributes() {
        Cookie session = new Cookie('counter', '1', '/', -1, false);
        Assert.areEqual('/', session.getPath(), 'path');
        Assert.areEqual(-1, session.getMaxAge(), 'max age');
        Assert.isFalse(session.isSecure(), 'not secure');
        Assert.areEqual('mock-deploy', session.getDomain(), 'domain');
        Assert.isNull(session.getSameSite(), 'default same site');

        Cookie strict = new Cookie('pref', 'dark', '/apex', 3600, true, 'Strict');
        Assert.isTrue(strict.isSecure(), 'secure');
        Assert.areEqual('Strict', strict.getSameSite(), 'same site');

        PageReference pageRef = new PageReference('/apex/Home');
        pageRef.setCookies(new Cookie[]{ session, strict });
        Assert.areEqual(2, pageRef.getCookies().size(), 'cookies stored');
        Assert.areEqual('dark', pageRef.getCookies().get('pref').getValue(), 'cookie value');
    }

    @IsTest
    static void messagesAreCollected() {
        Assert.isFalse(ApexPages.hasMessages(), 'no messages at start');
        ApexPages.addMessage(new ApexPages.Message(ApexPages.Severity.INFO, 'Hello'));
        ApexPages.addMessage(new ApexPages.Message(ApexPages.Severity.WARNING, 'Careful', 'More detail'));
        List<ApexPages.Message> messages = ApexPages.getMessages();
        Assert.areEqual(2, messages.size(), 'message count');
        Assert.areEqual('Hello', messages[0].getSummary(), 'summary');
        Assert.areEqual('Hello', messages[0].getDetail(), 'detail defaults to summary');
        Assert.areEqual(ApexPages.Severity.INFO, messages[0].getSeverity(), 'severity');
        Assert.areEqual('More detail', messages[1].getDetail(), 'detail');
        Assert.isTrue(ApexPages.hasMessages(), 'has messages');
        Assert.isTrue(ApexPages.hasMessages(ApexPages.Severity.WARNING), 'has warning');
        Assert.isFalse(ApexPages.hasMessages(ApexPages.Severity.FATAL), 'no fatal');
        Assert.isFalse(ApexPages.hasMessages(ApexPages.Severity.CONFIRM), 'no confirm');

        try {
            throw new IllegalArgumentException('Bad input');
        } catch (Exception ex) {
            ApexPages.addMessages(ex);
        }
        Assert.isTrue(ApexPages.hasMessages(ApexPages.Severity.ERROR), 'exception is an error');
        Assert.areEqual('Bad input', ApexPages.getMessages()[2].getSummary(), 'exception message');
    }

    @IsTest
    static void messagesStartEmptyInEachTest() {
        Assert.areEqual(0, ApexPages.getMessages().size(), 'messages cleared');
        ApexPages.addMessage(new ApexPages.Message(ApexPages.Severity.CONFIRM, 'Done'));
        Assert.isTrue(ApexPages.hasMessages(ApexPages.Severity.CONFIRM), 'confirm');
    }

    @IsTest
    static void standardControllerActions() {
        Account account = new Account(Name = 'Controller', Industry = 'Energy');
        insert account;
        Account partial = [SELECT Id, Name FROM Account WHERE Id = :account.Id];
        ApexPages.StandardController controller = new ApexPages.StandardController(partial);
        controller.addFields(new List<String>{ 'Industry' });
        Assert.areEqual('Energy', partial.Industry, 'addFields loads field');

        Assert.areEqual('/' + String.valueOf(account.Id).left(15) + '/e?retURL=%2F' + String.valueOf(account.Id).left(15), controller.edit().getUrl(), 'edit url');
        partial.Name = 'Changed';
        controller.reset();
        Assert.areEqual('Controller Triggered', partial.Name, 'reset restores');
        Assert.areEqual('Energy', partial.Industry, 'reset keeps added field');

        partial.Name = 'Saved';
        Assert.areEqual('/' + String.valueOf(account.Id).left(15), controller.save().getUrl(), 'save url');
        Account saved = [SELECT Name FROM Account WHERE Id = :account.Id];
        Assert.areEqual('Saved', saved.Name, 'saved value');

        Assert.areEqual('/setup/own/deleteredirect.jsp?delID=' + String.valueOf(account.Id).left(15) + '&retURL=%2F001%2Fo', controller.delete().getUrl(), 'delete url');
        Assert.areEqual(0, [SELECT Id FROM Account WHERE Id = :account.Id].size(), 'deleted');
    }

    @IsTest
    static void standardControllerSaveFailure() {
        Account account = new Account(Name = 'Reject');
        ApexPages.StandardController controller = new ApexPages.StandardController(account);
        Assert.isNull(controller.save(), 'failed save returns null');
        Assert.isTrue(ApexPages.hasMessages(ApexPages.Severity.ERROR), 'failure message');
        Assert.isTrue(ApexPages.getMessages()[0].getSummary().contains('Name is rejected'), 'failure text');
        account.Name = 'Accepted';
        Assert.isNotNull(controller.save(), 'retry succeeds');
        Assert.isNotNull(controller.getId(), 'inserted id');
    }

    private static List<Contact> makeContacts(Integer count) {
        List<Contact> contacts = new List<Contact>();
        for (Integer i = 0; i < count; i++) {
            contacts.add(new Contact(LastName = 'Pager' + (10 + i)));
        }
        insert contacts;
        return contacts;
    }

    @IsTest
    static void setControllerPaginates() {
        List<Contact> contacts = makeContacts(25);
        ApexPages.StandardSetController controller = new ApexPages.StandardSetController(contacts);
        Assert.areEqual(20, controller.getPageSize(), 'default page size');
        Assert.areEqual(25, controller.getResultSize(), 'result size');
        Assert.areEqual(1, controller.getPageNumber(), 'first page');
        Assert.areEqual(20, controller.getRecords().size(), 'full page');
        Assert.isTrue(controller.getHasNext(), 'has next');
        Assert.isFalse(controller.getHasPrevious(), 'no previous');
        controller.next();
        Assert.areEqual(2, controller.getPageNumber(), 'second page');
        Assert.areEqual(5, controller.getRecords().size(), 'partial page');
        Assert.isFalse(controller.getHasNext(), 'no next');
        Assert.isTrue(controller.getHasPrevious(), 'has previous');
        controller.previous();
        Assert.areEqual(1, controller.getPageNumber(), 'back');
        controller.setPageSize(10);
        controller.last();
        Assert.areEqual(3, controller.getPageNumber(), 'last page');
        controller.first();
        List<Contact> shown = (List<Contact>) controller.getRecords();
        Assert.areEqual(contacts[0].Id, shown[0].Id, 'first record');

        Assert.areEqual(0, controller.getSelected().size(), 'nothing selected');
        controller.setSelected(new List<Contact>{ contacts[1] });
        Assert.areEqual(contacts[1].Id, controller.getSelected()[0].Id, 'selected record');
    }

    @IsTest
    static void setControllerFromLocatorSavesAndCancels() {
        makeContacts(3);
        ApexPages.StandardSetController controller = new ApexPages.StandardSetController(
            Database.getQueryLocator('SELECT Id, LastName, Title FROM Contact ORDER BY LastName'));
        Assert.areEqual(3, controller.getResultSize(), 'locator size');
        Contact row = (Contact) controller.getRecords()[0];
        row.Title = 'Discarded';
        controller.cancel();
        Assert.areEqual('Discarded', row.Title, 'cancel keeps edits');

        row.Title = 'Kept';
        controller.setSelected(new List<SObject>{ controller.getRecords()[1] });
        Contact template = (Contact) controller.getRecord();
        Assert.isNull(template.Id, 'prototype has no id');
        template.Title = 'Mass';
        controller.save();
        Assert.isFalse(ApexPages.hasMessages(), 'save succeeded');
        List<Contact> stored = [SELECT Title FROM Contact ORDER BY LastName];
        Assert.areEqual('Kept', stored[0].Title, 'inline edit saved');
        Assert.areEqual('Mass', stored[1].Title, 'mass edit saved');
        Assert.isNull(stored[2].Title, 'untouched row');

        ApexPages.StandardSetController inline = new ApexPages.StandardSetController([SELECT Id FROM Contact]);
        Assert.areEqual(3, inline.getResultSize(), 'inline query list');
    }
}
