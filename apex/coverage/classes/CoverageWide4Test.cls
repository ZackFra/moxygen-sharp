@IsTest
private class CoverageWide4Test {
    static Integer calls = 0;
    static Integer bump() { calls++; return calls; }

    class Chain {
        Integer total = 0;
        Chain() { total += 1; }
        Chain(Integer n) {
            total += n;
            if (n > 0) { this(); }
        }
        Integer readTotal() { return total; }
    }

    @IsTest static void wideDates() {
        Date d = Date.newInstance(0, 0, 1);
        System.assertEquals('0002-12-01', String.valueOf(d));
        System.assertEquals(2, d.year());
        System.assertEquals(12, d.month());
        System.assertEquals('0002-11-30', String.valueOf(Date.newInstance(0, 0, 0)));
        System.assertEquals('0006-01-01', String.valueOf(Date.newInstance(-5, 1, 1)));
        System.assertEquals('10000-01-01', String.valueOf(Date.newInstance(10000, 1, 1)));
        System.assertEquals('0002-12-31', String.valueOf(Date.newInstance(0, 1, 1).addDays(-1)));
        System.assert(d < Date.newInstance(1970, 1, 1));
        System.assertEquals(Date.newInstance(1970, 1, 1), d.addDays(d.daysBetween(Date.newInstance(1970, 1, 1))));
        Long ms = Datetime.newInstanceGmt(0, 0, 1).getTime();
        System.assert(ms < -62135596800000L);
        System.assertEquals(ms, Datetime.newInstance(ms).getTime());
    }

    @IsTest static void addressInstances() {
        Address a = (Address) Address.class.newInstance();
        System.assertNotEquals(null, a);
        System.assertEquals(null, a.getCity());
        System.assertNotEquals(null, Location.class.newInstance());
        JSONParser p = JSON.createParser('{"city":"Austin","latitude":30.5}');
        p.nextToken();
        Address b = (Address) p.readValueAs(Address.class);
        System.assertEquals('Austin', b.getCity());
        System.assertEquals(30.5, b.getLatitude());
        System.assert(JSON.serialize(b).contains('"city":"Austin"'));
    }

    @IsTest static void statements() {
        + bump();
        System.assertEquals(1, calls);
        Object o = new Chain(5);
        System.assertEquals(6, ((Chain) o).READTOTAL());
        System.assertEquals(0, new Chain(0).readTotal());
    }

    @IsTest static void metadataText() {
        Wide4Meta__mdt row = Wide4Meta__mdt.getInstance('Default');
        System.assertEquals('LAST_N_DAYS:7', 'LAST_N_DAYS:' + row.Flag__c);
        System.assert(row.get('Flag__c') instanceof String);
    }

    @IsTest static void scopedBind() {
        insert new List<Account>{ new Account(Name = 'alpha'), new Account(Name = 'beta') };
        String q = 'SELECT Id FROM Account';
        if (q != null) {
            String tmpFilter = '%lph%';
            q += ' WHERE Name LIKE :tmpFilter';
        }
        System.assertEquals(1, Database.query(q).size());
    }

    @IsTest static void linkedEntity() {
        Opportunity o = new Opportunity(Name = 'opp', StageName = 'Prospecting', CloseDate = Date.today());
        insert o;
        ContentVersion v = new ContentVersion(Title = 't', PathOnClient = 't.txt', VersionData = Blob.valueOf('x'));
        insert v;
        Id d = [SELECT ContentDocumentId FROM ContentVersion WHERE Id = :v.Id].ContentDocumentId;
        insert new ContentDocumentLink(LinkedEntityId = o.Id, ContentDocumentId = d, ShareType = 'V');
        ContentDocumentLink link = [SELECT LinkedEntity.Name FROM ContentDocumentLink WHERE LinkedEntityId = :o.Id];
        System.assertEquals('opp', link.LinkedEntity.Name);
    }

    @IsTest static void replacements() {
        System.assertEquals('/r/.+', '/r/{id}'.replaceAll('\\{(.+?)$', '\\.+'));
        System.assertEquals('$1b', 'ab'.replaceAll('(a)', '\\$1'));
        System.assertEquals('\\b', 'ab'.replaceFirst('a', '\\\\'));
        System.assertEquals('a5b', 'ab'.replaceAll('(a)', '$15'));
    }
    class InnerException extends Exception {}

    @IsTest static void runtimeValues() {
        Object days = new List<Date>();
        System.assert(days instanceof List<Datetime>);
        Object stamps = new List<Datetime>();
        System.assert(!(stamps instanceof List<Date>));
        System.assertEquals('InnerException:[]: m', String.valueOf(new InnerException('m')));
        System.assertEquals(1, new Set<SObject>{ new Account(Name = 'a'), new Account(Name = 'a') }.size());
        System.assertEquals('CoverageWide4Test.InnerException', new InnerException('m').getTypeName());
    }

    @IsTest static void rejectedCalls() {
        String mail;
        try { Messaging.sendEmail(new List<Messaging.SingleEmailMessage>{ new Messaging.SingleEmailMessage() }); }
        catch (EmailException e) { mail = e.getMessage(); }
        System.assert(mail.contains('Add a recipient'));
    }
}
