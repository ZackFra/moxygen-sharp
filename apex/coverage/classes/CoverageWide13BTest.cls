@IsTest
private class CoverageWide13BTest {
    static Product2 prod(String n) { return new Product2(Name = 'w13' + n); }

    static String error(Database.SaveResult r) {
        Assert.isFalse(r.isSuccess());
        Assert.areEqual('INVALID_FIELD', String.valueOf(r.getErrors()[0].getStatusCode()));
        return r.getErrors()[0].getMessage();
    }

    static void reset() { Wide13BLog.mode = null; Wide13BLog.held = null; Wide13BLog.ops.clear(); }

    @IsTest static void namedParents() {
        reset();
        Contact c = new Contact(LastName = 'Doe');
        insert c;
        Account a = new Account(Name = 'Acme');
        insert a;
        Task t = new Task(WhatId = a.Id, Subject = 's');
        insert t;
        Task q = [SELECT What.Name FROM Task WHERE Id = :t.Id];
        Name n = (Name) q.What;
        Assert.areEqual('Acme Triggered', n.Name);
        Assert.areEqual('Acme Triggered', ((Name) q.getSObject('What')).Name);

        insert new Note(ParentId = c.Id, Title = 'n');
        Note y = [SELECT Parent.Name, Parent.Type, Parent.FirstName FROM Note];
        Assert.areEqual('Name', String.valueOf(y.Parent.getSObjectType()));
        Assert.areEqual('Contact', y.Parent.Type);
        Assert.isNull(y.Parent.FirstName);
        String json = JSON.serialize(y.Parent);
        Assert.isTrue(json.contains('/sobjects/Contact/'), json);
        Assert.isFalse(json.contains('FirstName'), json);

        insert new Attachment(ParentId = c.Id, Name = 'n', Body = Blob.valueOf('b'));
        Attachment z = [SELECT Parent.Name FROM Attachment];
        Assert.areEqual('Doe', ((Name) z.Parent).Name);
    }

    @IsTest static void references() {
        reset();
        Account a = new Account(Name = 'Acme');
        insert a;
        insert new Contact(LastName = 'Doe', Email = 'jo@example.com');
        List<Database.SaveResult> rs = Database.insert(new List<Contact>{
            new Contact(LastName = 'ok'),
            new Contact(LastName = 'n', Account = new Account(Name = 'Acme')),
            new Contact(LastName = 'n', Account = new Account(Name = 'Acme', Site = 's')),
            new Contact(LastName = 'n', Account = new Account()),
            new Contact(LastName = 'n', AccountId = a.Id, Account = new Account(Name = 'Acme')),
            new Contact(LastName = 'ok2', Account = a)
        }, false);
        Assert.isTrue(rs[0].isSuccess());
        Assert.areEqual('Field name provided, Name is not an External ID or indexed field for Account', error(rs[1]));
        Assert.areEqual('More than 1 field provided in an external foreign key reference in entity: Account', error(rs[2]));
        Assert.areEqual('No fields provided in an external foreign key reference in entity: Account', error(rs[3]));
        Assert.areEqual('Cannot specify both an external ID reference Account and a salesforce id, AccountId', error(rs[4]));
        Assert.isTrue(rs[5].isSuccess());

        Case k = new Case(Subject = 'n', Contact = new Contact(Email = 'jo@example.com'));
        insert k;
        Assert.isNull(k.ContactId);
        Assert.isNotNull([SELECT ContactId FROM Case WHERE Id = :k.Id].ContactId);
        Assert.areEqual('Foreign key external ID: no@example.com not found for field Email in entity Contact',
            error(Database.insert(new Case(Subject = 'n', Contact = new Contact(Email = 'no@example.com')), false)));

        Contact p = new Contact(LastName = 'n');
        p.putSObject('Account', new Account(Name = 'Acme'));
        try {
            insert new List<Contact>{ new Contact(LastName = 'ok'), p };
            Assert.fail('expected failure');
        } catch (DmlException e) {
            Assert.areEqual(1, e.getDmlIndex(0));
        }
    }

    @IsTest static void mixedTypes() {
        reset();
        List<SObject> rows = new List<SObject>{ prod('a'), new Campaign(Name = 'w13c'), prod('b') };
        Wide13BLog.mode = 'log';
        insert rows;
        Assert.areEqual('BEFORE_INSERT:a AFTER_INSERT:a BEFORE_INSERT:c AFTER_INSERT:c BEFORE_INSERT:b AFTER_INSERT:b', Wide13BLog.seen());
        Wide13BLog.ops.clear();
        delete rows;
        Assert.areEqual('BEFORE_DELETE:a AFTER_DELETE:a BEFORE_DELETE:c AFTER_DELETE:c BEFORE_DELETE:b AFTER_DELETE:b', Wide13BLog.seen());
    }

    @IsTest static void retryRequired() {
        reset();
        List<Product2> rows = new List<Product2>{ prod('g'), prod('h') };
        insert rows;
        rows[1].Name = null;
        Wide13BLog.mode = 'log';
        List<Database.SaveResult> rs = Database.update(rows, false);
        Assert.isTrue(rs[0].isSuccess());
        Assert.isFalse(rs[1].isSuccess());
        Assert.areEqual('BEFORE_UPDATE:g_ AFTER_UPDATE:g BEFORE_UPDATE:g AFTER_UPDATE:g', Wide13BLog.seen());
    }

    @IsTest static void allOrNone() {
        reset();
        Wide13BLog.mode = 'two';
        try {
            insert new List<Product2>{ prod('a'), prod('b') };
            Assert.fail('expected failure');
        } catch (DmlException e) {
            Assert.areEqual(2, e.getNumDml());
            Assert.areEqual(0, e.getDmlIndex(0));
            Assert.areEqual('w13a', e.getDmlMessage(0));
        }
        Assert.areEqual('BEFORE_INSERT:ab AFTER_INSERT:a', Wide13BLog.seen());
        Wide13BLog.ops.clear();
        try {
            insert new List<Product2>{ new Product2(), prod('g') };
            Assert.fail('expected failure');
        } catch (DmlException e) {
            Assert.areEqual(0, e.getDmlIndex(0));
        }
        Assert.areEqual('BEFORE_INSERT:_g AFTER_INSERT:g', Wide13BLog.seen());
    }

    @IsTest static void strayErrors() {
        reset();
        Product2 p = prod('a');
        p.addError('x');
        Wide13BLog.mode = 'log';
        insert p;
        Assert.isTrue(p.hasErrors());
        Assert.areEqual('BEFORE_INSERT:a AFTER_INSERT:a', Wide13BLog.seen());

        Product2 q = prod('b');
        Wide13BLog.held = q;
        Wide13BLog.mode = 'held';
        Assert.isTrue(Database.insert(q, false).isSuccess());
        Assert.isTrue(q.hasErrors());
    }

    @IsTest static void trace() {
        reset();
        Wide13BLog.mode = 'fail';
        try {
            insert prod('a');
            Assert.fail('expected failure');
        } catch (DmlException e) {
            String m = e.getMessage();
            Assert.isTrue(m.contains('\n\nClass.Wide13BLog.fail: line '), m);
            Assert.isTrue(m.contains('\nTrigger.Wide13BProduct2: line '), m);
            Assert.isTrue(m.endsWith(', column 1: []'), m);
        }
    }

    @IsTest static void isolated() {
        reset();
        Product2 p = new Product2(Name = 'w13a', Description = 'mine');
        Wide13BLog.mode = 'mut';
        insert p;
        Assert.areEqual('mine', p.Description);
        Assert.areEqual('changed', [SELECT Description FROM Product2 WHERE Id = :p.Id].Description);
        p.Description = 'again';
        update p;
        Assert.areEqual('again', p.Description);
        Assert.areEqual('changed', [SELECT Description FROM Product2 WHERE Id = :p.Id].Description);
    }
}
