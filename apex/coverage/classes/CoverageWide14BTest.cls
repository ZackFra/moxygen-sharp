@IsTest
private class CoverageWide14BTest {
    static Wide14B__c row(String n) { return new Wide14B__c(Name = n, Req__c = 'r', Txt__c = 's'); }
    static Wide14B__c tooLong() { return new Wide14B__c(Name = 't', Req__c = 'r', Txt__c = '0123456789abc'); }
    static void use(String mode) { Wide14BLog.mode = mode; Wide14BLog.held = null; Wide14BLog.ops.clear(); }
    static String code(Database.SaveResult r) { return String.valueOf(r.getErrors()[0].getStatusCode()); }

    @IsTest static void lines() {
        try {
            Wide14BLog.stop();
            Assert.fail('expected failure');
        } catch (Wide14BLog.StopException e) {
            Assert.areEqual(13, e.getLineNumber());
            Assert.isTrue(e.getStackTraceString().startsWith('Class.Wide14BLog.stop: line 13, column 1\nClass.CoverageWide14BTest.lines: line 10, column 1'), e.getStackTraceString());
        }
    }

    @IsTest static void retryValidation() {
        use('log');
        List<Wide14B__c> rows = new List<Wide14B__c>{ row('g'), row('v') };
        List<Database.SaveResult> rs = Database.insert(rows, false);
        Assert.isTrue(rs[0].isSuccess());
        Assert.areEqual('FIELD_CUSTOM_VALIDATION_EXCEPTION', code(rs[1]));
        Assert.areEqual('BEFORE_INSERT:gv AFTER_INSERT:g BEFORE_INSERT:g AFTER_INSERT:g', Wide14BLog.seen());
        Assert.areEqual('S-0001', [SELECT Seq__c FROM Wide14B__c WHERE Id = :rows[0].Id].Seq__c);
        Savepoint sp = Database.setSavepoint();
        insert row('h');
        Database.rollback(sp);
        Wide14B__c last = row('z');
        insert last;
        Assert.areEqual('S-0002', [SELECT Seq__c FROM Wide14B__c WHERE Id = :last.Id].Seq__c);
    }

    @IsTest static void hiddenCaller() {
        use('mut');
        Wide14B__c a = row('a');
        Wide14BLog.held = a;
        insert a;
        Assert.areEqual('BEFORE_INSERT:a AFTER_INSERT:a s:false', Wide14BLog.seen());
        Assert.isNotNull(a.Id);
        Assert.areEqual('s', a.Txt__c);
        Wide14BLog.ops.clear();
        update a;
        Assert.areEqual('BEFORE_UPDATE:a AFTER_UPDATE:a s:true', Wide14BLog.seen());
        Assert.areEqual('m', [SELECT Txt__c FROM Wide14B__c WHERE Id = :a.Id].Txt__c);
    }

    @IsTest static void overlong() {
        use('log');
        List<Database.SaveResult> rs = Database.insert(new List<Wide14B__c>{ row('g'), tooLong() }, false);
        Assert.areEqual('STRING_TOO_LONG', code(rs[1]));
        Assert.areEqual('BEFORE_INSERT:g AFTER_INSERT:g', Wide14BLog.seen());
        Wide14BLog.ops.clear();
        try {
            insert tooLong();
            Assert.fail('expected failure');
        } catch (DmlException e) {
            Assert.areEqual('STRING_TOO_LONG', String.valueOf(e.getDmlType(0)));
        }
        Assert.areEqual(0, Wide14BLog.ops.size());
        use('grow');
        rs = Database.insert(new List<Wide14B__c>{ row('g'), row('x') }, false);
        Assert.areEqual('Wide14BTrigger: data changed by trigger for field Txt: data value too large: (value has been hidden)', rs[0].getErrors()[0].getMessage());
    }

    @IsTest static void unknownOwner() {
        Database.SaveResult r = Database.insert(new Contact(LastName = 'o', OwnerId = '005000000000009'), false);
        Assert.areEqual('INVALID_CROSS_REFERENCE_KEY', code(r));
        r = Database.insert(new Case(Subject = 'o', OwnerId = '00G000000000009'), false);
        Assert.areEqual('INVALID_CROSS_REFERENCE_KEY', code(r));
        Assert.isTrue(Database.insert(new Contact(LastName = 'o', OwnerId = UserInfo.getUserId()), false).isSuccess());
    }

    @IsTest static void uncaught() {
        use('mix');
        List<Wide14B__c> rows = new List<Wide14B__c>{ row('b'), row('x'), row('g') };
        List<Database.SaveResult> rs = Database.insert(rows, false);
        Assert.areEqual('FIELD_CUSTOM_VALIDATION_EXCEPTION', code(rs[0]));
        Assert.areEqual('CANNOT_INSERT_UPDATE_ACTIVATE_ENTITY', code(rs[1]));
        Assert.areEqual('CANNOT_INSERT_UPDATE_ACTIVATE_ENTITY', code(rs[2]));
        Assert.isTrue(rs[2].getErrors()[0].getMessage().endsWith('Class.Wide14BLog.stop: line 13, column 1\nClass.Wide14BLog.run: line 25, column 1\nTrigger.Wide14BTrigger: line 4, column 1'), rs[2].getErrors()[0].getMessage());
        Assert.isNull(rows[2].Id);
        Assert.areEqual(0, [SELECT COUNT() FROM Wide14B__c]);
        try {
            insert new List<Wide14B__c>{ row('b'), row('x') };
            Assert.fail('expected failure');
        } catch (DmlException e) {
            Assert.areEqual(2, e.getNumDml());
            Assert.areEqual('nope', e.getDmlMessage(0));
            Assert.areEqual('CANNOT_INSERT_UPDATE_ACTIVATE_ENTITY', String.valueOf(e.getDmlType(1)));
        }
    }

    @IsTest static void staticField() {
        Wide14BLog.held = row('a');
        Wide14BLog.held.addError('x');
        Assert.isTrue(Wide14BLog.held.hasErrors());
    }
}
