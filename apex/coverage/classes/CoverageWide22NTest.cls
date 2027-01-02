@IsTest
private class CoverageWide22NTest {
    @IsTest
    static void declaredExternalSharingModel() {
        EntityDefinition e = [SELECT InternalSharingModel, ExternalSharingModel FROM EntityDefinition WHERE QualifiedApiName = 'Wide22MShared__c'];
        Assert.areEqual('ReadWrite', e.InternalSharingModel);
        Assert.areEqual('Read', e.ExternalSharingModel);
    }

    @IsTest
    static void nullListsStayNullWhenTyped() {
        List<Contact> children = new Account().getSObjects('Contacts');
        Assert.isNull(children);
        List<SObject> rows;
        List<Contact> typed = rows;
        Assert.isNull(typed);
        Integer seen = 0;
        for (Contact c : new Account().getSObjects('Contacts')) seen++;
        Assert.areEqual(0, seen);
    }

    static User std() { User u=new User(LastName='loc',Alias='loc',Email='loc@example.com',Username='w18c'+Crypto.getRandomInteger()+'@example.com',TimeZoneSidKey='GMT',LocaleSidKey='en_US',EmailEncodingKey='UTF-8',LanguageLocaleKey='en_US',ProfileId=[SELECT Id FROM Profile WHERE Name='Standard User'].Id); System.runAs(new User(Id=UserInfo.getUserId())){insert u;} return u; }
    static ContentVersion file() { ContentVersion c=new ContentVersion(Title='T',PathOnClient='a.txt',VersionData=Blob.valueOf('hello')); insert c; return [SELECT Id, ContentDocumentId FROM ContentVersion WHERE Id=:c.Id]; }
    without sharing class Open {
        void go(Id d, Id v) {
            insert new ContentVersion(ContentDocumentId = d, Title = 'T2', PathOnClient = 'b.txt', VersionData = Blob.valueOf('y'));
            update new ContentVersion(Id = v, Title = 'Z');
            delete new ContentDocument(Id = d);
        }
    }
    with sharing class Closed {
        Database.SaveResult go(Id d) {
            return Database.insert(new ContentVersion(ContentDocumentId = d, Title = 'T2', PathOnClient = 'b.txt', VersionData = Blob.valueOf('y')), false);
        }
    }

    @IsTest
    static void fileWritesFollowSharingMode() {
        User u = std();
        ContentVersion c = file();
        Id d = c.ContentDocumentId;
        System.runAs(u) {
            Database.Error e = new Closed().go(d).getErrors()[0];
            Assert.areEqual(StatusCode.INSUFFICIENT_ACCESS_ON_CROSS_REFERENCE_ENTITY, e.getStatusCode());
            Assert.areEqual('insufficient access rights on cross-reference id: ' + String.valueOf(d).left(15), e.getMessage());
            new Open().go(d, c.Id);
        }
        Assert.areEqual(0, [SELECT COUNT() FROM ContentDocument WHERE Id = :d]);
    }
}
