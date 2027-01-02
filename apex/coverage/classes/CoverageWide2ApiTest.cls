@IsTest
private class CoverageWide2ApiTest {
    class Conn extends DataSource.Connection {
        override global List<DataSource.Table> sync() {
            return new List<Datasource.Table>{ DataSource.Table.get('T', 'Name', new List<DataSource.Column>{ DataSource.Column.text('Name', 20) }) };
        }
        override global DataSource.TableResult query(DataSource.QueryContext c) {
            return DataSource.TableResult.get(c, DataSource.QueryUtils.process(c, new List<Map<String, Object>>{ new Map<String, Object>{'Name' => 'abc'} }));
        }
    }
    static Integer emails(List<Messaging.Email> e) { return e.size(); }
    DataSource.FilterType ft;
    static Integer errs(List<Database.Error> e) { return e.size(); }
    static Integer count(List<Messaging.SendEmailResult> r) { return r.size(); }
    static Integer count(List<Database.SaveResult> r) { return -1; }

    @IsTest static void email() {
        Messaging.EmailFileAttachment att = new Messaging.EmailFileAttachment();
        att.setInline(true);
        System.assert(att.getInline());
        Messaging.SingleEmailMessage m = new Messaging.SingleEmailMessage();
        m.toAddresses = new List<String>{'a@example.com'};
        m.saveAsActivity = false;
        m.subject = 's';
        m.setFileAttachments(new List<Messaging.EmailFileAttachment>{att});
        att.setBody(Blob.valueOf('x'));
        m.setTemplateID(null);
        m.setPlainTextBody('b');
        m.SaveAsActivity = true;
        System.assert(m.getSaveAsActivity());
        System.assertEquals(1, emails(new List<Messaging.SingleEmailMessage>{m}));
        Integer statusCode = 200;
        if (statusCode >= 2000) System.assert(false);
        System.assertEquals(200, statusCode);
        System.assertEquals('s', m.getSubject());
        Messaging.SingleEmailMessage[] all = new List<Messaging.SingleEmailMessage>{m};
        System.assertEquals(1, count(Messaging.sendEmail(all)));
        System.assertEquals(0, errs(Messaging.sendEmail(all)[0].getErrors()));
    }

    @IsTest static void apis() {
        System.assertEquals(0, Limits.getDatabaseTime());
        System.assert(Limits.getLimitDatabaseTime() > 0);
        new Account(Name = 'a').recalculateFormulas();
        List<Schema.DescribeTabSetResult> tabs = Schema.describeTabs();
        System.assertEquals(1, tabs.size());
        System.assertEquals(0, QuickAction.describeQuickActions(new List<String>{'X'}).size());
        List<Datacloud.FindDuplicatesResult> d = Datacloud.FindDuplicates.findDuplicates(new List<SObject>{new DupItem__c(Name = 'x')});
        System.assertEquals(0, d[0].getDuplicateResults()[0].getMatchResults()[0].getSize());
        StatusCode sc = StatusCode.DUPLICATE_VALUE;
        System.assertEquals(StatusCode.DUPLICATE_VALUE, sc);
        Component.Apex.OutputPanel p = new Component.Apex.OutputPanel();
        p.layout = 'block';
        p.childComponents.add(new Component.Apex.OutputText());
        ApexPages.Component c = p;
        System.assertEquals(1, c.childComponents.size());
        ApexPages.Component custom = new Component.Wide2Card(Title = 'T');
        System.assert(custom instanceof Component.Wide2Card);
        System.assertEquals('T', ((Component.Wide2Card) custom).Title);
    }

    @IsTest static void dataSource() {
        CoverageWide2ApiTest h = new CoverageWide2ApiTest();
        DataSource.Filter f = new DataSource.Filter();
        f.type = DataSource.FilterType.EQUALS;
        h.ft = f.type;
        System.assertEquals(DataSource.FilterType.EQUALS, h.ft);
        Conn c = new Conn();
        System.assertEquals('Name', c.sync()[0].columns[0].name);
        DataSource.SearchContext s = new DataSource.SearchContext();
        s.searchPhrase = 'b';
        DataSource.TableSelection ts = new DataSource.TableSelection();
        ts.tableSelected = 'T';
        s.tableSelections = new List<DataSource.TableSelection>{ts};
        System.assertEquals(1, DataSource.SearchUtils.searchByName(s, c)[0].rows.size());
    }

    @IsTest static void feeds() {
        ConnectApi.FeedItemInput i = new ConnectApi.FeedItemInput();
        ConnectApi.TextSegmentInput t = new ConnectApi.TextSegmentInput();
        t.text = 'hi';
        i.body = new ConnectApi.MessageBodyInput();
        i.body.messageSegments.add(t);
        i.subjectId = UserInfo.getUserId();
        i.feedElementType = ConnectApi.FeedElementType.FeedItem;
        i.visibility = ConnectApi.FeedItemVisibilityType.AllUsers;
        ConnectApi.FeedElement e = ConnectApi.ChatterFeeds.postFeedElement(null, i);
        System.assertEquals('hi', [SELECT Body FROM FeedItem WHERE Id = :e.id].Body);
    }
}
