@IsTest
private class CoverageWide19BTest {
    static String keys(SObject row) {
        return String.join(new List<String>(row.getPopulatedFieldsAsMap().keySet()), ',');
    }

    static String err(String soql) {
        try { Database.query(soql); } catch (QueryException e) { return e.getMessage().substringBefore('. If you'); }
        return 'ok';
    }

    static Account seed() {
        Account a = new Account(Name = 'Zq', Phone = '1', Site = 's');
        insert a;
        insert new Contact(LastName = 'Zc', FirstName = 'F', AccountId = a.Id);
        return a;
    }

    static Wide16B__c custom() {
        Wide16B__c p = new Wide16B__c(Name = 'p', T__c = 'pt', N__c = 1);
        insert p;
        Wide16B__c r = new Wide16B__c(Name = 'a', T__c = 't', N__c = 3, L__c = p.Id);
        insert r;
        return r;
    }

    static String pick(List<Account> rows) { return 'list'; }
    static String pick(Account row) { return row.Name; }

    @IsTest static void parentsInInitializers() {
        Account a = seed();
        List<Contact> cs = [SELECT Account.Name, Account.Parent.Name, Owner.Name, CreatedBy.Name FROM Contact];
        Contact x = cs[0];
        List<Account> l = new List<Account>{ x.Account };
        Assert.areEqual(a.Id, l[0].Id);
        Assert.areEqual(2, new List<Account>{ a, x.Account }.size());
        Assert.areEqual(1, new Set<Account>{ x.Account }.size());
        Assert.areEqual(a.Id, new Map<String, Account>{ 'k' => x.Account }.get('k').Id);
        Assert.isTrue(new Map<Id, Account>(new List<Account>{ x.Account }).containsKey(a.Id));
        Assert.areEqual(1, new List<User>{ x.Owner }.size());
        Assert.areEqual(1, new List<User>{ x.CreatedBy }.size());
        Assert.areEqual(1, new List<Account>{ cs[0].Account }.size());
        Assert.areEqual(x.Account.Name, pick(x.Account));
    }

    @IsTest static void unknownRelatedColumns() {
        Assert.areEqual('No such column \'Nope\' on entity \'User\'', err('SELECT Owner.Nope FROM Account'));
        Assert.areEqual('No such column \'Nope\' on entity \'User\'', err('SELECT Parent.Owner.Nope FROM Account'));
        Assert.areEqual('No such column \'Nope\' on entity \'User\'', err('SELECT Id FROM Account WHERE Owner.Nope = \'a\''));
        Assert.areEqual('No such column \'Nope\' on entity \'User\'', err('SELECT Id FROM Account ORDER BY Owner.Nope'));
        Assert.areEqual('Invalid field: \'Owner.Nope\'', err('SELECT Owner.Nope, COUNT(Id) FROM Account GROUP BY Owner.Nope'));
        Assert.areEqual('No such column \'Nope\' on entity \'Contact\'', err('SELECT (SELECT Nope FROM Contacts) FROM Account'));
        Assert.areEqual('No such column \'Nope\' on entity \'Account\'', err('SELECT (SELECT Account.Nope FROM Contacts) FROM Account'));
        Assert.areEqual('No such column \'Nope\' on entity \'Name\'', err('SELECT What.Nope FROM Task'));
        Assert.areEqual('No such column \'Nope\' on entity \'UserRecordAccess\'', err('SELECT UserRecordAccess.Nope FROM Account'));
        Assert.areEqual('No such column \'Nope__c\' on entity \'Account\'', err('SELECT Parent.Nope__c FROM Account'));
        Assert.areEqual('No such column \'Nope\' on entity \'Wide16B__c\'', err('SELECT L__r.Nope FROM Wide16B__c'));
        Assert.areEqual('No such column \'Nope\' on entity \'Name\'', err('SELECT Owner.Nope FROM Wide16B__c'));
        Assert.areEqual('ok', err('SELECT Owner.Profile.Name, What.Type, Who.Email FROM Task WHERE What.Type = \'Account\''));
        Assert.areEqual('ok', err('SELECT Owner.Type, Owner.Email FROM Case ORDER BY Owner.Name'));
        Assert.areEqual('ok', err('SELECT UserRecordAccess.HasReadAccess, Owner.UserRole.Name FROM Account'));
        Assert.areEqual('ok', err('SELECT L__r.T__c, (SELECT T__c FROM Wide16BL__r WHERE N__c > 1 ORDER BY T__c) FROM Wide16B__c'));
    }

    @IsTest static void unresolvedDottedBinds() {
        String s = 'x';
        Assert.areEqual('Variable does not exist: nope.x', err('SELECT Id FROM Account WHERE Name = :nope.x'));
        Assert.areEqual('Variable does not exist: nope.x.y', err('SELECT Id FROM Account WHERE Name IN :nope.x.y'));
        Assert.areEqual('Variable does not exist: Label.x', err('SELECT Id FROM Account WHERE Name = :Label.x'));
        Assert.areEqual('Variable does not exist: s.x', err('SELECT Id FROM Account WHERE Name = :s.x'));
        Assert.areEqual('unexpected token: \'(\'', err('SELECT Id FROM Account WHERE OwnerId = :UserInfo.getUserId()'));
        Assert.areEqual(0, Database.query('SELECT Id FROM Account WHERE Name = :s AND CreatedDate = LAST_N_DAYS:3').size());
    }

    @IsTest static void emptyAddressIsListed() {
        Account a = seed();
        Account x = [SELECT BillingAddress FROM Account WHERE Id = :a.Id];
        Assert.areEqual('BillingAddress,Id', keys(x));
        Assert.isNull(x.getPopulatedFieldsAsMap().get('BillingAddress'));
        Assert.isTrue(x.isSet('BillingAddress'));
        Assert.isNull(x.get('BillingAddress'));
        Assert.areEqual('Account:{BillingAddress=null, Id=' + a.Id + '}', String.valueOf(x));
        Assert.isTrue(JSON.serialize(x).contains('"BillingAddress":null,"Id"'));
        Assert.areEqual('BillingAddress,Id', keys(x.clone(true)));
        Assert.areEqual('BillingAddress', keys(x.clone()));
        a.BillingCity = 'C';
        update a;
        Assert.isTrue(JSON.serialize([SELECT BillingAddress FROM Account WHERE Id = :a.Id]).contains('{"city":"C","country":null,"geocodeAccuracy":null,'));
        x.Name = 'Zq2';
        update x;
        Assert.areEqual('MailingAddress,OtherAddress,Id', keys([SELECT MailingAddress, OtherAddress FROM Contact]));
    }

    @IsTest static void fieldsFunction() {
        Account a = seed();
        Wide16B__c r = custom();
        Id i = r.Id;
        String std = 'Id,OwnerId,IsDeleted,Name,CreatedDate,CreatedById,LastModifiedDate,LastModifiedById,SystemModstamp';
        Assert.areEqual(std, keys(Database.query('SELECT FIELDS(STANDARD) FROM Wide16B__c WHERE Id = :i')[0]));
        Assert.areEqual('T__c,' + std, keys(Database.query('SELECT FIELDS(STANDARD), T__c FROM Wide16B__c WHERE Id = :i')[0]));
        Assert.areEqual('L__c,' + std, keys([SELECT (SELECT FIELDS(STANDARD) FROM Wide16BL__r) FROM Wide16B__c WHERE Name = 'p'].Wide16BL__r[0]));
        Assert.isTrue(keys([SELECT FIELDS(STANDARD) FROM Account WHERE Id = :a.Id]).startsWith('Id,IsDeleted,Name,BillingAddress,ShippingAddress,Phone,'));
        Assert.isTrue(keys([SELECT FIELDS(STANDARD), Owner.Name FROM Account WHERE Id = :a.Id]).startsWith('OwnerId,Id,IsDeleted,Name,'));
        Assert.areEqual('duplicate field selected: Phone', err('SELECT Phone, FIELDS(STANDARD) FROM Account'));
        Assert.areEqual('duplicate field selected: Industry', err('SELECT FIELDS(STANDARD), toLabel(Industry) FROM Account'));
        Assert.areEqual('duplicate field selected: Name', err('SELECT FIELDS(STANDARD), a.Name FROM Account a'));
        Assert.areEqual('duplicate field selected: Title', err('SELECT (SELECT Title, FIELDS(STANDARD) FROM Contacts) FROM Account'));
        Assert.areEqual('Invalid field: \'standard\'', err('SELECT FIELDS(standard), FIELDS(STANDARD) FROM Account'));
        Assert.areEqual('Invalid field: \'CUSTOM\'', err('SELECT FIELDS(CUSTOM), FIELDS(STANDARD) FROM Account'));
        Assert.areEqual('The SOQL FIELDS function only supports arguments of (all), (custom), (standard); (FOO) is not supported.', err('SELECT FIELDS(FOO) FROM Account'));
        Assert.areEqual('ok', err('SELECT FIELDS(STANDARD), format(CreatedDate) cd FROM Account'));
    }

    @IsTest static void parentRows() {
        seed();
        Assert.areEqual('Id,Phone,Name', keys([SELECT Account.Phone, Account.Id, Account.Name FROM Contact].Account));
        Assert.areEqual('Id,Name,OwnerId,Phone,Owner', keys([SELECT Account.Name, Account.Owner.Name, Account.Phone FROM Contact].Account));
        Assert.areEqual('Id,Name', keys([SELECT Account.BillingCity, Account.Name FROM Contact].Account));
        Assert.areEqual('Id', keys([SELECT Account.Parent.Name FROM Contact].Account));
        Contact lone = new Contact(LastName = 'lone');
        insert lone;
        lone = [SELECT Account.Name FROM Contact WHERE Id = :lone.Id];
        Assert.areEqual('Id', keys(lone));
        Assert.isFalse(JSON.serialize(lone).contains('Account'));
    }

    @IsTest static void unqueriedFormulasStayHidden() {
        Wide16B__c r = custom();
        Id i = r.Id;
        Wide16B__c x = [SELECT T__c, L__r.T__c, L__r.Name FROM Wide16B__c WHERE Id = :i];
        Assert.areEqual('T__c,L__c,Id,L__r', keys(x));
        Assert.areEqual('Id,T__c,Name', keys(x.L__r));
        Assert.areEqual('Id,T__c,F__c', keys([SELECT L__r.T__c, L__r.Id, L__r.F__c FROM Wide16B__c WHERE Id = :i].L__r));
        Wide16B__c one = [SELECT T__c FROM Wide16B__c WHERE Id = :i];
        Assert.areEqual('T__c', keys(one.clone()));
        Wide16B__c p = [SELECT (SELECT T__c FROM Wide16BL__r) FROM Wide16B__c WHERE Name = 'p'];
        Assert.areEqual('L__c,Id,T__c', keys(p.Wide16BL__r[0]));
        Assert.isTrue(JSON.serialize(p).contains('"Wide16BL__r":{"totalSize":1,"done":true,"records":['));
        Assert.isFalse(JSON.serialize([SELECT T__c, (SELECT Id FROM Wide16BL__r) FROM Wide16B__c WHERE Id = :i]).contains('Wide16BL__r'));
        Assert.areEqual('T__c,Id,nn', keys(Database.query('SELECT format(N__c) nn, T__c FROM Wide16B__c WHERE Id = :i')[0]));
        Assert.areEqual('Id,nn', keys(Database.query('SELECT format(N__c) nn FROM Wide16B__c WHERE Id = :i')[0]));
    }

    @IsTest static void deserializedOrder() {
        Account x = (Account) JSON.deserialize('{"Name":"n","Phone":"1","Fax":"f"}', Account.class);
        x.Site = 's';
        Assert.areEqual('Site,Phone,Fax,Name', keys(x));
        Assert.areEqual('Site,Phone,Fax,Name', keys(x.clone()));
        Assert.areEqual('{"attributes":{"type":"Account"},"Site":"s","Phone":"1","Fax":"f","Name":"n"}', JSON.serialize(x));
        x = (Account) JSON.deserialize('{"phone":"1","NAME":"n","site":"s","id":"001000000000001AAA"}', Account.class);
        Assert.areEqual('Site,Phone,Id,Name', keys(x));
        x = (Account) JSON.deserialize('{"Parent":{"Phone":"1","Name":"p"},"Phone":"1","Name":"n"}', Account.class);
        Assert.areEqual('Parent,Phone,Name', keys(x));
        Assert.isTrue(JSON.serialize(x).startsWith('{"attributes":{"type":"Account"},"Parent":{'));
        x = (Account) JSON.deserialize('{"Contacts":{"totalSize":1,"done":true,"records":[{"LastName":"l","FirstName":"f","Title":"t"}]},"Phone":"1","Name":"n"}', Account.class);
        Assert.areEqual('Contacts,Phone,Name', keys(x));
        Assert.areEqual('FirstName,Title,LastName', keys(x.Contacts[0]));
        Assert.areEqual('Site,Description,Rating,Website,Sic,Name,AccountNumber,Industry,Type,Phone,TickerSymbol,SicDesc,Fax', keys((Account) JSON.deserialize('{"Name":"v","Phone":"v","Site":"v","Fax":"v","Website":"v","Industry":"v","Type":"v","Rating":"v","TickerSymbol":"v","AccountNumber":"v","Sic":"v","SicDesc":"v","Description":"v"}', Account.class)));
        Account plain = new Account();
        plain.Name = 'n';
        plain.Phone = '1';
        Assert.areEqual('Name,Phone', keys(plain));
    }

    @IsTest static void relationshipLimits() {
        Assert.areEqual('missing value at \'ORDER\'', err('SELECT Id FROM Account WHERE Id IN (SELECT AccountId FROM Contact ORDER BY LastName)'));
        Assert.areEqual('missing value at \'GROUP\'', err('SELECT Id FROM Account WHERE Id IN (SELECT AccountId FROM Contact GROUP BY AccountId)'));
        Assert.areEqual('Maximum 2 semi join sub-selects are allowed', err('SELECT Id FROM Account WHERE Id IN (SELECT AccountId FROM Contact) AND Id IN (SELECT AccountId FROM Opportunity) AND Id IN (SELECT AccountId FROM Case)'));
        Assert.areEqual('The inner and outer selects should not be on the same object type', err('SELECT Id FROM Account WHERE Id IN (SELECT Id FROM Account)'));
        Assert.areEqual('Entity \'Task\' is not supported for semi join inner selects', err('SELECT Id FROM Account WHERE Id IN (SELECT WhatId FROM Task)'));
        Assert.areEqual('The inner select field \'Account.Id\' cannot have more than one level of relationships', err('SELECT Id FROM Account WHERE Id IN (SELECT Account.Id FROM Contact)'));
        Assert.areEqual('No such column \'Nope\' on entity \'Contact\'', err('SELECT Id FROM Account WHERE Id IN (SELECT Nope FROM Contact)'));
        Assert.isTrue(err('SELECT Id FROM Account WHERE Id IN (SELECT AccountId FROM Nope)').startsWith('sObject type \'Nope\' is not supported'));
        Assert.areEqual('ok', err('SELECT Id FROM Account WHERE Name = \'a\' AND (Id IN (SELECT AccountId FROM Contact))'));
        Assert.areEqual('cannot query foreign key relationships more than 5 levels away from the root SObject', err('SELECT Parent.Parent.Parent.Parent.Parent.Parent.Name FROM Account'));
        Assert.areEqual('ok', err('SELECT Parent.Parent.Parent.Parent.Parent.Name FROM Account'));
        Assert.areEqual('unexpected token: \'FOR\'', err('SELECT Id, (SELECT Id FROM Contacts FOR UPDATE) FROM Account'));
        Assert.areEqual('SOQL OFFSET clause may not appear in a sub-query where the parent query retrieves more than one record', err('SELECT Id, (SELECT Id FROM Contacts LIMIT 1 OFFSET 1) FROM Account'));
        Assert.areEqual('ok', err('SELECT Id, (SELECT Id FROM Contacts LIMIT 1 OFFSET 1) FROM Account LIMIT 1'));
    }

    @IsTest static void orderAndDateEdges() {
        insert new List<Account>{ new Account(Name = 'b', Industry = 'Banking'), new Account(Name = 'a'), new Account(Name = 'c', Industry = 'Apparel') };
        Assert.areEqual('c', [SELECT Name FROM Account ORDER BY Name DESC, Name ASC][0].Name.left(1));
        Assert.areEqual('a', [SELECT Name FROM Account ORDER BY Industry NULLS LAST][0].Name.left(1));
        Assert.isNull([SELECT Industry i FROM Account GROUP BY Industry ORDER BY Industry NULLS LAST][0].get('i'));
        insert new List<Contact>{ new Contact(LastName = 'a'), new Contact(LastName = '1'), new Contact(LastName = '_d'), new Contact(LastName = '-e') };
        List<Contact> sorted = [SELECT LastName FROM Contact ORDER BY LastName];
        Assert.areEqual('_d', sorted[0].LastName);
        Assert.areEqual('-e', sorted[1].LastName);
        Assert.areEqual('1', sorted[2].LastName);
        Assert.areEqual('unexpected token: \'DESC\'', err('SELECT Id FROM Account ORDER BY Name NULLS LAST DESC'));
        Assert.areEqual('unexpected token: \'DESC\'', err('SELECT Id FROM Account ORDER BY Name ASC DESC'));
        Assert.areEqual('unexpected token: \'NULLS\'', err('SELECT Id FROM Account ORDER BY Phone NULLS FIRST NULLS LAST'));
        Assert.areEqual('missing value at \'<EOF>\'', err('SELECT Id FROM Account ORDER BY Name NULLS'));
        Assert.areEqual('unexpected token: \'<EOF>\'', err('SELECT Id FROM Account ORDER BY Name,'));
        Assert.areEqual('formatting is only supported in the SELECT list', err('SELECT Id FROM Account ORDER BY FORMAT(Name)'));
        Assert.areEqual('Invalid aggregate function: toLabel', err('SELECT Id FROM Account ORDER BY toLabel(Industry)'));
        String w = 'SELECT Id FROM Opportunity WHERE CloseDate ';
        Assert.areEqual('unexpected token: \'-\'', err(w + '= LAST_N_DAYS:-1'));
        Assert.areEqual('missing value at \'x\'', err(w + '= LAST_N_DAYS:x'));
        Assert.areEqual('unexpected token: \'TODAY\'', err(w + '= TODAY:3'));
        Assert.areEqual('unexpected token: \'-\'', err(w + '= 2020-1-1'));
        Assert.areEqual('cannot mix special dates and regular dates in one IN condition', err(w + 'IN (2020-01-01, TODAY)'));
        Assert.areEqual('ok', err(w + 'IN (TODAY, YESTERDAY) AND CreatedDate > LAST_N_DAYS : 3'));
    }
}
