@IsTest
private class CoverageWide24BTest {
    static String putError(SObject x, String f, Object v) {
        try { x.put(f, v); } catch (Exception e) { return e.getMessage(); }
        return 'ok';
    }

    static String linkError(SObject x, String f, SObject v) {
        try { x.putSObject(f, v); } catch (Exception e) { return e.getMessage(); }
        return 'ok';
    }

    static String setError(SObject x, String f) {
        try { x.isSet(f); } catch (Exception e) { return e.getMessage(); }
        return 'ok';
    }

    static String recalcError(List<SObject> rows) {
        try { Formula.recalculateFormulas(rows); } catch (Exception e) { return e.getMessage(); }
        return 'ok';
    }

    static String code(Database.SaveResult r) {
        return r.isSuccess() ? 'ok' : String.valueOf(r.getErrors()[0].getStatusCode());
    }

    static W24P__c parent() {
        W24P__c p = new W24P__c(Name = 'p', Key__c = 'Ab', Cs__c = 'Cd', Num__c = 5, Amt__c = 3);
        insert p;
        return p;
    }

    @IsTest static void putChecks() {
        SObject a = new Account();
        Assert.areEqual('Field CreatedDate is not editable', putError(a, 'CreatedDate', Datetime.now()));
        Assert.areEqual('Field SystemModstamp is not editable', putError(a, 'SystemModstamp', null));
        Assert.areEqual('Invalid field Name for Contact', putError(new Contact(), 'Name', 'x'));
        Assert.areEqual('Invalid field BillingAddress for Account', putError(a, 'BillingAddress', null));
        Assert.areEqual('Invalid field Parent for Account', putError(a, 'Parent', 'x'));
        Assert.areEqual('Invalid field Contacts for Account', putError(a, 'Contacts', null));
        Assert.areEqual('Argument cannot be null.', putError(a, null, 'x'));
        Assert.areEqual('Illegal assignment from String to Datetime', putError(new Task(), 'ReminderDateTime', '2020-01-02 03:04:05'));
        Assert.areEqual('Field IsClosed is not editable', putError(new Task(), 'IsClosed', true));
        a.put('AnnualRevenue', 5);
        Object v = a.get('AnnualRevenue');
        Assert.isFalse(v instanceof Integer);
        Assert.isTrue(v instanceof Decimal);
        try { a.get(Contact.LastName); Assert.fail(); } catch (SObjectException e) { Assert.areEqual('Contact.LastName does not belong to SObject type Account', e.getMessage()); }
        try { a.get(''); Assert.fail(); } catch (SObjectException e) { Assert.isTrue(e.getMessage().startsWith('Invalid field')); }
    }

    @IsTest static void setAndHash() {
        SObject a = new Account(Name = 'a');
        Assert.areEqual('Invalid field: Nope', setError(a, 'Nope'));
        Assert.areEqual('Invalid field: Parent', setError(a, 'Parent'));
        Assert.areEqual('Argument cannot be null.', setError(a, null));
        Assert.areEqual('Invalid field: Nope__c', setError(new W24P__c(), 'Nope__c'));
        Assert.isFalse(a.isSet(Contact.LastName));
        Assert.isTrue(a.isSet('Name'));
        Assert.areEqual(System.hashCode(a), System.hashCode(new Account(Name = 'a')));
        Map<String, Object> copy = a.getPopulatedFieldsAsMap().clone();
        copy.put('z', 1);
        Assert.areEqual(2, copy.size());
    }

    @IsTest static void relationships() {
        Contact c = new Contact();
        Assert.isNull(c.putSObject('account', new Account(Name = 'o')));
        Assert.isTrue(c.getPopulatedFieldsAsMap().containsKey('Account'));
        Assert.areEqual('o', c.putSObject('Account', new Account(Name = 'q')).get('Name'));
        Assert.areEqual('Illegal assignment from Contact to Contact', linkError(c, 'Account', new Contact()));
        Assert.areEqual('Illegal assignment from Account to Task', linkError(new Task(), 'Who', new Account()));
        Assert.areEqual('Illegal assignment from Group to Contact', linkError(c, 'Owner', new Group()));
        Assert.areEqual('ok', linkError(new Case(), 'Owner', new Group(Name = 'g')));
        Assert.areEqual('ok', linkError(new Task(), 'What', new Account()));
        Assert.areEqual('Invalid relationship Nope for Contact', linkError(c, 'Nope', new Account()));
        Assert.areEqual('Invalid relationship AccountId for Contact', linkError(c, 'AccountId', new Account()));
        Assert.areEqual('Argument cannot be null.', linkError(c, null, new Account()));
        try { c.getSObject('LastName'); Assert.fail(); } catch (SObjectException e) { Assert.areEqual('Invalid relationship LastName for Contact', e.getMessage()); }
        try { c.getSObject(Contact.LastName); Assert.fail(); } catch (SObjectException e) { Assert.areEqual('Contact.LastName is not a relationship', e.getMessage()); }
        try { c.getSObject(Account.ParentId); Assert.fail(); } catch (SObjectException e) { Assert.areEqual('Account.Parent does not belong to SObject type Contact', e.getMessage()); }
        try { new Account().getSObjects('Parent'); Assert.fail(); } catch (SObjectException e) { Assert.areEqual('Invalid aggregate relationship Parent for Account', e.getMessage()); }
        try { new Account().getSObjects('Nope'); Assert.fail(); } catch (SObjectException e) { Assert.areEqual('Invalid aggregate relationship Nope for Account', e.getMessage()); }

        c.clear();
        Assert.isNull(c.getSObject('Account'));
        c.Account = null;
        Assert.isTrue(c.getPopulatedFieldsAsMap().containsKey('Account'));
        c.clear();
        Assert.isTrue(c.getPopulatedFieldsAsMap().isEmpty());

        W24K__c k = new W24K__c();
        k.putSObject('p__r', new W24P__c(Name = 'n'));
        Assert.isTrue(k.getPopulatedFieldsAsMap().containsKey('P__r'));
        Assert.areEqual('Illegal assignment from W24R__c to W24K__c', linkError(k, 'P__r', new W24R__c()));
    }

    @IsTest static void clones() {
        Account a = new Account(Name = 'Zq');
        Assert.isFalse(a.clone().isClone());
        Assert.isNull(a.clone().getCloneSourceId());
        insert a;
        insert new Contact(LastName = 'Zc', AccountId = a.Id);
        Account y = a.clone();
        Assert.isTrue(y.isClone());
        Assert.areEqual(a.Id, y.getCloneSourceId());
        Assert.areEqual(a.Id, y.clone().getCloneSourceId());
        Assert.isFalse(a.clone(true).isClone());
        Assert.isNull(a.clone(true).getCloneSourceId());
        insert y;
        Assert.areEqual(a.Id, y.getCloneSourceId());
        Assert.areEqual(y.Id, y.clone().getCloneSourceId());

        Account x = [SELECT Name, SystemModstamp, (SELECT LastName FROM Contacts) FROM Account WHERE Id = :a.Id];
        Assert.isTrue(x.clone().getPopulatedFieldsAsMap().containsKey('SystemModstamp'));
        Account deep = x.clone(true, true);
        Assert.isTrue(deep.Contacts[0] === x.Contacts[0]);
        SObject one = [SELECT Name FROM Account WHERE Id = :a.Id].clone();
        Assert.isTrue(one.isClone());
        x.clear();
        Assert.isTrue(x.getPopulatedFieldsAsMap().isEmpty());

        Case k = new Case(Subject = 's');
        insert k;
        Case q = [SELECT CaseNumber, Subject FROM Case WHERE Id = :k.Id];
        Assert.isFalse(q.clone().getPopulatedFieldsAsMap().containsKey('CaseNumber'));
        Assert.isTrue(q.clone(false, false, false, true).getPopulatedFieldsAsMap().containsKey('CaseNumber'));
    }

    @IsTest static void formulas() {
        Assert.areEqual('Expected a non-null list of SObjects', recalcError(null));
        Assert.areEqual('Cannot recalculate formulas on a mixed set of entities', recalcError(new List<SObject>{ new Account(), new Contact() }));
        Assert.areEqual('Cannot recalculate formulas with null in set of entities', recalcError(new List<SObject>{ null }));
        Assert.areEqual(0, Formula.recalculateFormulas(new List<SObject>{ new Case() }).size());
        W24P__c p = new W24P__c(Amt__c = 3);
        Assert.isTrue(Formula.recalculateFormulas(new List<SObject>{ p })[0].isSuccess());
        Assert.areEqual(6, p.Dbl__c);
    }

    @IsTest static void typeOfKeepsId() {
        Account a = new Account(Name = 'Zq', Phone = '1');
        insert a;
        Task t = new Task(WhatId = a.Id);
        insert t;
        SObject x = [SELECT Subject, TYPEOF What WHEN Account THEN Phone, Name END FROM Task WHERE Id = :t.Id];
        Assert.areEqual('WhatId,Id,What', String.join(new List<String>(x.getPopulatedFieldsAsMap().keySet()), ','));
    }

    @IsTest static void uniqueAndExternalIds() {
        W24P__c p = parent();
        Assert.areEqual('DUPLICATE_VALUE', code(Database.insert(new W24P__c(Key__c = 'aB'), false)));
        Assert.areEqual('DUPLICATE_VALUE', code(Database.insert(new W24P__c(Num__c = 5), false)));
        Database.UpsertResult r = Database.upsert(new W24P__c(Key__c = 'aB'), W24P__c.Key__c);
        Assert.areEqual(p.Id, r.getId());
        r = Database.upsert(new W24P__c(Cs__c = 'cD'), W24P__c.Cs__c);
        Assert.isTrue(r.isCreated());
        r = Database.upsert(new W24P__c(Cs__c = 'Cd'), W24P__c.Cs__c);
        Assert.areEqual(p.Id, r.getId());
        r = Database.upsert(new W24P__c(Num__c = 5), W24P__c.Num__c);
        Assert.areEqual(p.Id, r.getId());

        delete p;
        W24P__c again = new W24P__c(Key__c = 'ab');
        insert again;
        Database.UndeleteResult u = Database.undelete(p.Id, false);
        Assert.areEqual('DUPLICATE_VALUE', String.valueOf(u.getErrors()[0].getStatusCode()));
        delete again;
        undelete p;
        Assert.areEqual(1, [SELECT COUNT() FROM W24P__c WHERE Key__c = 'Ab']);
    }

    @IsTest static void autoNumbers() {
        W24P__c p = parent();
        W24K__c k = new W24K__c(P__c = p.Id);
        insert k;
        String seq = [SELECT Seq__c FROM W24P__c].Seq__c;
        Assert.areEqual('Q-0010', seq);
        Assert.areEqual('K-001', [SELECT Name FROM W24K__c].Name);
        Assert.areEqual(p.Id, Database.upsert(new W24P__c(Seq__c = seq, Name = 'x'), W24P__c.Seq__c).getId());
    }

    @IsTest static void customLinks() {
        W24P__c p = parent();
        Assert.areEqual('REQUIRED_FIELD_MISSING', code(Database.insert(new W24K__c(), false)));
        Assert.areEqual('FIELD_INTEGRITY_EXCEPTION', code(Database.insert(new W24R__c(Acct__c = p.Id), false)));
        W24K__c k = new W24K__c(P__r = new W24P__c(Key__c = 'ab'));
        insert k;
        Assert.areEqual(p.Id, [SELECT P__c FROM W24K__c].P__c);

        W24R__c r = new W24R__c(Soft__c = p.Id);
        insert r;
        r.Self__c = r.Id;
        Assert.areEqual('CIRCULAR_DEPENDENCY', code(Database.update(r, false)));

        W24R__c hard = new W24R__c(Hard__c = p.Id);
        insert hard;
        Assert.isFalse(Database.delete(p, false).isSuccess());
        delete hard;

        delete p;
        Assert.areEqual(0, [SELECT COUNT() FROM W24K__c]);
        Assert.isNull([SELECT Soft__c FROM W24R__c].Soft__c);
        Assert.areEqual('ENTITY_IS_DELETED', code(Database.insert(new W24K__c(P__c = p.Id), false)));
        undelete p;
        Assert.areEqual(1, [SELECT COUNT() FROM W24K__c]);
        Assert.areEqual(p.Id, [SELECT Soft__c FROM W24R__c].Soft__c);
    }
}
