@IsTest
private class CoverageWide7CTest {
    static ContentVersion file(String path) {
        ContentVersion v = new ContentVersion(Title = 'Doc', PathOnClient = path, VersionData = Blob.valueOf('abc'));
        insert v;
        return [SELECT Id, ContentDocumentId, ContentBodyId, FirstPublishLocationId, PublishStatus, Origin, Checksum, FileType, IsMajorVersion FROM ContentVersion WHERE Id = :v.Id];
    }

    @IsTest static void newFileIsPrivateAndLinkedToOwner() {
        ContentVersion v = file('a.md');
        System.assertEquals(UserInfo.getUserId(), v.FirstPublishLocationId);
        System.assertEquals('R', v.PublishStatus);
        System.assertEquals('C', v.Origin);
        System.assertEquals('MARKDOWN', v.FileType);
        System.assertEquals('900150983cd24fb0d6963f7d28e17f72', v.Checksum);
        System.assert(v.IsMajorVersion);
        System.assert(String.valueOf(v.ContentBodyId).startsWith('05T'));
        ContentDocumentLink link = [SELECT LinkedEntityId, ShareType, Visibility FROM ContentDocumentLink WHERE ContentDocumentId = :v.ContentDocumentId];
        System.assertEquals(UserInfo.getUserId(), link.LinkedEntityId);
        System.assertEquals('I', link.ShareType);
        System.assertEquals('AllUsers', link.Visibility);
    }

    @IsTest static void sharingPublishesOnce() {
        Account a = new Account(Name = 'Acme');
        insert a;
        ContentVersion v = file('a.txt');
        insert new ContentDocumentLink(ContentDocumentId = v.ContentDocumentId, LinkedEntityId = a.Id, ShareType = 'V');
        System.assertEquals('P', [SELECT PublishStatus FROM ContentDocument WHERE Id = :v.ContentDocumentId].PublishStatus);
        System.assertEquals(2, [SELECT COUNT() FROM ContentDocumentLink WHERE ContentDocumentId = :v.ContentDocumentId]);
        Database.SaveResult again = Database.insert(new ContentDocumentLink(ContentDocumentId = v.ContentDocumentId, LinkedEntityId = a.Id), false);
        System.assertEquals(StatusCode.DUPLICATE_VALUE, again.getErrors()[0].getStatusCode());
        Database.SaveResult reuse = Database.insert(new ContentVersion(Title = 'x', PathOnClient = 'x.txt', ContentBodyId = v.ContentBodyId), false);
        System.assert(reuse.getErrors()[0].getMessage().contains('content bodies'));
    }

    @IsTest static void titlesStayInSync() {
        ContentVersion v = new ContentVersion(PathOnClient = 'dir/report.txt', VersionData = Blob.valueOf('abc'));
        insert v;
        v = [SELECT Title, ContentDocumentId FROM ContentVersion WHERE Id = :v.Id];
        System.assertEquals('report', v.Title);
        update new ContentVersion(Id = v.Id, Title = 'One');
        System.assertEquals('One', [SELECT Title FROM ContentDocument WHERE Id = :v.ContentDocumentId].Title);
        update new ContentDocument(Id = v.ContentDocumentId, Title = 'Two');
        System.assertEquals('Two', [SELECT Title FROM ContentVersion WHERE Id = :v.Id].Title);
        ContentVersion next = new ContentVersion(ContentDocumentId = v.ContentDocumentId, PathOnClient = 'n.txt', VersionData = Blob.valueOf('b'));
        insert next;
        System.assertEquals('Two', [SELECT Title FROM ContentVersion WHERE Id = :next.Id].Title);
    }

    @IsTest static void feedAttachmentSharesFile() {
        Account a = new Account(Name = 'Acme');
        insert a;
        ContentVersion v = file('a.txt');
        FeedItem post = new FeedItem(Body = 'hello', ParentId = a.Id);
        insert post;
        System.assertEquals('TextPost', [SELECT Type FROM FeedItem WHERE Id = :post.Id].Type);
        insert new FeedAttachment(FeedEntityId = post.Id, Type = 'Content', RecordId = v.Id);
        post = [SELECT Type, RelatedRecordId FROM FeedItem WHERE Id = :post.Id];
        System.assertEquals('ContentPost', post.Type);
        System.assertEquals(v.Id, post.RelatedRecordId);
        System.assertEquals(1, [SELECT COUNT() FROM ContentDocumentLink WHERE LinkedEntityId = :a.Id]);
    }

    @IsTest static void quoteDocumentCreatesFile() {
        Opportunity o = new Opportunity(Name = 'O', StageName = 'Prospecting', CloseDate = Date.today());
        insert o;
        Quote q = new Quote(Name = 'Q', OpportunityId = o.Id);
        insert q;
        QuoteDocument d = new QuoteDocument(QuoteId = q.Id, Document = Blob.valueOf('%PDF'));
        insert d;
        d = [SELECT Name, ContentVersionDocumentId FROM QuoteDocument WHERE Id = :d.Id];
        System.assertEquals('Q_V1.pdf', d.Name);
        System.assertEquals('PDF', [SELECT FileType FROM ContentVersion WHERE Id = :d.ContentVersionDocumentId].FileType);
        System.assertEquals(1, [SELECT COUNT() FROM ContentDocumentLink WHERE LinkedEntityId = :q.Id]);
        System.assertEquals('Product ID', QuoteLineItem.Product2Id.getDescribe().getLabel());
        System.assert(!QuoteLineItem.Subtotal.getDescribe().isUpdateable());
    }

    interface Sink { Object keep(Iterable<Object> v); Object keep(List<Object> v); Object keep(List<String> v); }
    class Keeper implements Sink {
        public Object keep(Iterable<Object> v) { return v; }
        public Object keep(List<String> v) { return v; }
    }

    @IsTest static void languageEdges() {
        System.assert('a000a0000000000000'.trim()instanceof Id);
        List<Integer> numbers = new List<Integer>{ 1, 2 };
        Sink s = new Keeper();
        Assert.areEqual(numbers, s.keep(numbers));
    }

    @IsTest static void userChecks() {
        User u = new User(LastName = 'W', Alias = 'w7c', Email = 'w7c@example.com', Username = 'w7c@example.com', TimeZoneSidKey = 'GMT',
            LocaleSidKey = 'en_US', EmailEncodingKey = 'UTF-8', LanguageLocaleKey = 'en_US', ProfileId = UserInfo.getProfileId());
        insert u;
        User twin = u.clone(false);
        System.assertEquals(StatusCode.DUPLICATE_USERNAME, Database.insert(twin, false).getErrors()[0].getStatusCode());
        User stampedTwin = u.clone(false);
        stampedTwin.Username = 'dup' + (Datetime.now().getTime() / 1000 * 1000 - 7200000 + 123) + '@example.com';
        insert stampedTwin;
        System.assertEquals(StatusCode.DUPLICATE_USERNAME, Database.insert(stampedTwin.clone(false), false).getErrors()[0].getStatusCode());
        for (Integer i = 0; i < 2; i++) {
            User stamped = u.clone(false);
            stamped.Username = 'w7c' + Datetime.now().getTime() + '@example.com';
            insert stamped;
        }
        System.assertEquals(StatusCode.INVALID_EMAIL_ADDRESS, Database.update(new User(Id = u.Id, Email = 'nope'), false).getErrors()[0].getStatusCode());
    }
}
