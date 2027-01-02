@IsTest
private class CoverageWide15BTest {
    static String err(Database.SaveResult r) {
        return r.isSuccess() ? 'ok' : r.getErrors()[0].getStatusCode() + ':' + r.getErrors()[0].getMessage();
    }
    static Id gold() {
        return Schema.SObjectType.Wide15B__c.getRecordTypeInfosByDeveloperName().get('Gold').getRecordTypeId();
    }
    static Wide15B__c load(Id i) {
        return [SELECT Blank__c, Third__c, Week__c, Yr__c, Doy__c, Day__c, Own__c, PLab__c, Pick__c, Pc__c, Any__c, None2__c FROM Wide15B__c WHERE Id = :i];
    }

    @IsTest static void depthMessage() {
        Wide15BLog.mode = 'rec';
        String m;
        try { insert new Wide15B__c(Name = 'a'); } catch (DmlException e) { m = e.getMessage(); }
        Wide15BLog.mode = null;
        List<String> l = m.split('\n');
        Assert.areEqual('Insert failed. First exception on row 0; first error: CANNOT_INSERT_UPDATE_ACTIVATE_ENTITY, Wide15BTrigger: execution of BeforeInsert', l[0]);
        Assert.areEqual('caused by: System.DmlException: Insert failed. First exception on row 0; first error: CANNOT_INSERT_UPDATE_ACTIVATE_ENTITY, Wide15BTrigger: maximum trigger depth exceeded', l[2]);
        Assert.areEqual('Wide15B trigger event BeforeInsert', l[3]);
        Assert.areEqual('Wide15B trigger event BeforeInsert: []', l[18]);
        Assert.areEqual(22, l.size(), m);
    }

    @IsTest static void undeleteException() {
        List<Wide15B__c> l = new List<Wide15B__c>{ new Wide15B__c(Name = 'a'), new Wide15B__c(Name = 'b') };
        insert l;
        delete l;
        Wide15BLog.mode = 'und';
        List<Database.UndeleteResult> r = Database.undelete(l, false);
        Wide15BLog.mode = null;
        for (Database.UndeleteResult x : r) {
            Assert.isFalse(x.isSuccess());
            Assert.isNotNull(x.getId());
            Assert.areEqual(StatusCode.CANNOT_INSERT_UPDATE_ACTIVATE_ENTITY, x.getErrors()[0].getStatusCode());
            Assert.isTrue(x.getErrors()[0].getMessage().startsWith('Wide15BTrigger: execution of AfterUndelete'));
        }
        Assert.areEqual(0, [SELECT COUNT() FROM Wide15B__c]);
    }

    @IsTest static void validationGlobals() {
        Assert.areEqual('FIELD_CUSTOM_VALIDATION_EXCEPTION:Rt!', err(Database.insert(new Wide15B__c(K__c = 'rt', RecordTypeId = gold()), false)));
        Assert.areEqual('ok', err(Database.insert(new Wide15B__c(K__c = 'lim', N__c = 9), false)));
        insert new Wide15BSet__c(SetupOwnerId = UserInfo.getOrganizationId(), Lim__c = 5);
        Assert.areEqual('FIELD_CUSTOM_VALIDATION_EXCEPTION:Lim!', err(Database.insert(new Wide15B__c(K__c = 'lim', N__c = 9), false)));
    }

    @IsTest static void formulas() {
        Wide15B__c a = new Wide15B__c(Name = 'a', D__c = Date.newInstance(2021, 1, 1));
        Wide15B__c b = new Wide15B__c(Name = 'b', N__c = 5, Pk__c = 'Red', MP__c = 'b');
        insert new List<Wide15B__c>{ a, b };
        Wide15B__c x = load(a.Id);
        Assert.areEqual(0, x.Blank__c);
        Assert.areEqual(53, x.Week__c);
        Assert.areEqual(2020, x.Yr__c);
        Assert.areEqual(1, x.Doy__c);
        Assert.areEqual(UserInfo.getLastName(), x.Own__c);
        Assert.areEqual('p', x.PLab__c);
        Assert.areEqual(25, x.Pc__c);
        Wide15B__c y = load(b.Id);
        Assert.areEqual(2, y.Third__c);
        Assert.areEqual('yci', y.Pick__c);
    }

    @IsTest static void dateValueZone() {
        User u = new User(Alias = 'w15', Email = 'w15b@example.com', EmailEncodingKey = 'UTF-8', LastName = 'W15', LanguageLocaleKey = 'en_US',
            LocaleSidKey = 'en_US', ProfileId = UserInfo.getProfileId(), TimeZoneSidKey = 'Asia/Tokyo', Username = 'w15b@example.com.w15');
        insert u;
        System.runAs(u) {
            Wide15B__c a = new Wide15B__c(Name = 'a', DT__c = Datetime.newInstanceGmt(2024, 3, 4, 20, 0, 0));
            insert a;
            Assert.areEqual(Date.newInstance(2024, 3, 5), load(a.Id).Day__c);
        }
    }

    @IsTest static void recalculate() {
        Wide15B__c a = new Wide15B__c(Name = 'a', N__c = 5);
        Assert.isTrue(Formula.recalculateFormulas(new List<SObject>{ a })[0].isSuccess());
        a.N__c = 10;
        Assert.areEqual('2', String.valueOf(a.Inv__c));
        a.N__c = 0;
        FormulaRecalcResult r = Formula.recalculateFormulas(new List<SObject>{ a })[0];
        Assert.isFalse(r.isSuccess());
        Assert.areEqual('Inv__c', r.getErrors()[0].getFieldName());
        Assert.areEqual('Division by zero', r.getErrors()[0].getFieldError());
    }

    @IsTest static void rollupLists() {
        Wide15B__c a = new Wide15B__c(Name = 'a');
        insert a;
        insert new List<Wide15BKid__c>{ new Wide15BKid__c(P__c = a.Id, Pk__c = 'Red'), new Wide15BKid__c(P__c = a.Id, Pk__c = 'Blue'), new Wide15BKid__c(P__c = a.Id, Pk__c = 'Green') };
        Wide15B__c x = load(a.Id);
        Assert.areEqual(2, x.Any__c);
        Assert.areEqual(1, x.None2__c);
    }

    @IsTest static void picklists() {
        String bad = 'INVALID_OR_NULL_FOR_RESTRICTED_PICKLIST:bad value for restricted picklist field: ';
        Assert.areEqual(bad + 'GreenL', err(Database.insert(new Wide15B__c(RecordTypeId = gold(), Pk__c = 'Green'), false)));
        Assert.areEqual(bad + 'y', err(Database.insert(new Wide15B__c(Pk__c = 'Red', Dp__c = 'y'), false)));
        Assert.areEqual(bad + 'on', err(Database.insert(new Wide15B__c(Dc__c = 'on'), false)));
        Wide15B__c a = new Wide15B__c(Pk__c = 'Red', Dp__c = 'x', C__c = true, Dc__c = 'on');
        insert a;
        Assert.areEqual(bad + 'y', err(Database.update(new Wide15B__c(Id = a.Id, Dp__c = 'y'), false)));
        Assert.areEqual('ok', err(Database.update(new Wide15B__c(Id = a.Id, Pk__c = 'Blue'), false)));
    }

    @IsTest static void duplicateExternalId() {
        insert new List<Wide15B__c>{ new Wide15B__c(Ext__c = 'x'), new Wide15B__c(Ext__c = 'x') };
        Database.UpsertResult r = Database.upsert(new Wide15B__c(Ext__c = 'x'), Wide15B__c.Ext__c, false);
        Assert.isTrue(r.getErrors()[0].getMessage().startsWith('Ext: more than one record found'), r.getErrors()[0].getMessage());
    }
}
