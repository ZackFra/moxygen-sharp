@IsTest private class CoverageWide18CTest {
    static String o(Object x) { return x == null ? 'null' : String.valueOf(x); }
    static String dr(Database.DeleteResult r){return r.isSuccess()?'ok':r.getErrors()[0].getStatusCode()+':'+r.getErrors()[0].getMessage();}
    static String sr(Database.SaveResult r){return r.isSuccess()?'ok':r.getErrors()[0].getStatusCode()+':'+r.getErrors()[0].getMessage()+r.getErrors()[0].getFields();}
    static String rs(List<Invocable.Action.Result> l){ String s=l.size()+':'; for(Invocable.Action.Result r:l){ s+=r.isSuccess(); if(r.getErrors()!=null) for(Invocable.Action.Error e:r.getErrors()) s+=' E['+e.getCode()+'|'+e.getMessage()+']'; else s+=' Enull'; Map<String,Object> m=r.getOutputParameters(); if(m==null) s+=' Onull'; else { List<String> k=new List<String>(m.keySet()); k.sort(); for(String q:k) s+=' '+q+'='+(q.contains('Guid')?'G':String.valueOf(m.get(q))); } s+=' ;'; } return s; }
    static String qr(QuickAction.QuickActionResult rq){ String s=rq.isSuccess()+' '+rq.isCreated()+' '+rq.getSuccessMessage()+' '+(rq.getContextId()==null?'nc':'c')+' '+(rq.getIds()==null?'ni':String.valueOf(rq.getIds().size())); if(rq.getErrors()==null) s+=' ne'; else for(Database.Error e:rq.getErrors()) s+=' E['+e.getStatusCode()+'|'+e.getMessage()+'|'+e.getFields()+']'; return s; }
    static User std() { User u=new User(LastName='loc',Alias='loc',Email='loc@example.com',Username='w18c'+Crypto.getRandomInteger()+'@example.com',TimeZoneSidKey='GMT',LocaleSidKey='en_US',EmailEncodingKey='UTF-8',LanguageLocaleKey='en_US',ProfileId=[SELECT Id FROM Profile WHERE Name='Standard User'].Id); System.runAs(new User(Id=UserInfo.getUserId())){insert u;} return u; }
    static ContentVersion file() { ContentVersion c=new ContentVersion(Title='T',PathOnClient='a.txt',VersionData=Blob.valueOf('hello')); insert c; return [SELECT Id, ContentDocumentId FROM ContentVersion WHERE Id=:c.Id]; }

    @IsTest static void valuesz05() {
        String r;
        try { Object v='-'; Compression.ZipWriter w=new Compression.ZipWriter(); w.addEntry(null,Blob.valueOf('a')); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!compression.ZipException:Entry name empty', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void valuesz06() {
        String r;
        try { Object v='-'; Compression.ZipWriter w=new Compression.ZipWriter(); w.addEntry('a',null); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=-', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void valuesz07() {
        String r;
        try { Object v='-'; Compression.ZipWriter w=new Compression.ZipWriter(); w.addEntry('',Blob.valueOf('a')); v=w.getEntries()[0].getName(); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!compression.ZipException:Entry name empty', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void valuesz13() {
        String r;
        try { Object v='-'; Compression.ZipWriter w=new Compression.ZipWriter(); w.addEntry('a.txt',Blob.valueOf('hello hello hello')); Compression.ZipEntry e=w.getEntries()[0]; v='['+e.getComment()+']'+e.getCompressedSize()+' '+e.getUncompressedSize()+' '+e.getMethod()+' '+(e.getLastModifiedTime()==null)+' '+e.getContent(); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=[null]-1 17 DEFLATED false Blob[17]', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void valuesz16() {
        String r;
        try { Object v='-'; Compression.ZipWriter w=new Compression.ZipWriter(); w.addEntry('a.txt',Blob.valueOf('hello hello hello')); Compression.ZipReader q=new Compression.ZipReader(w.getArchive()); v=String.valueOf(q.getEntry('a.txt')).left(300); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=a.txt', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void valuesz22() {
        String r;
        try { Object v='-'; v=new Compression.ZipReader(null); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!compression.ZipException:Could not load Zip Error reading Zip content from SeekableInMemoryByteChannel', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void valuesz32() {
        String r;
        try { Object v='-'; Compression.ZipWriter w=new Compression.ZipWriter(); w.addEntry('a.txt',Blob.valueOf('hello hello hello')); Compression.ZipReader q=new Compression.ZipReader(w.getArchive()); v=JSON.serialize(q.getEntry('a.txt')); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.JSONException:Type unsupported in JSON: isolates.java.apex.JavaStubHolder', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void valuesu01() {
        String r;
        try { Object v='-'; v=UUID.fromString('+1-2-3-4-5'); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=00000001-0002-0003-0004-000000000005', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void valuesu02() {
        String r;
        try { Object v='-'; v=UUID.fromString('1-2-3-4-'); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.IllegalArgumentException:', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void valuesu05() {
        String r;
        try { Object v='-'; v=UUID.fromString('123e4567-e89b-12d3-a456-4266141740001'); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.IllegalArgumentException:UUID string too large', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void valuesu06() {
        String r;
        try { Object v='-'; v=UUID.fromString('FFFFFFFFFFFFFFFFF-2-3-4-5'); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.IllegalArgumentException:Error at index 15 in: "FFFFFFFFFFFFFFFFF"', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void valuesu15() {
        String r;
        try { Object v='-'; v=JSON.deserialize('"1-2-3-4-5"',UUID.class); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=00000001-0002-0003-0004-000000000005', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void valuesl06() {
        String r;
        try { Object v='-'; v=Location.getDistance(Location.newInstance(37.7749,-122.4194),Location.newInstance(40.7128,-74.0060),null); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.NullPointerException:Argument 3 cannot be null', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void valuesl07() {
        String r;
        try { Object v='-'; v=Location.getDistance(Location.newInstance(37.7749,-122.4194),null,'km'); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.NullPointerException:Argument 2 cannot be null', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void valuesl08() {
        String r;
        try { Object v='-'; v=Location.getDistance(null,Location.newInstance(37.7749,-122.4194),'km'); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.NullPointerException:Argument 1 cannot be null', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void valuesl09() {
        String r;
        try { Object v='-'; v=Location.newInstance(37.7749,-122.4194).getDistance(null,'km'); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.NullPointerException:Argument 1 cannot be null', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void valuesl23() {
        String r;
        try { Object v='-'; Account a=new Account(Name='a',BillingLatitude=10,BillingLongitude=20,BillingCity='c'); insert a; Address x=[SELECT BillingAddress FROM Account WHERE Id=:a.Id].BillingAddress; v=x+' '+x.getDistance(Location.newInstance(11,20),'km'); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=System.Address[getCity=c;getCountry=null;getCountryCode=null;getGeocodeAccuracy=null;getPostalCode=null;getState=null;getStateCode=null;getStreet=null;] 111.19508372419142', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void valuest69() {
        String r;
        try { Object v='-'; v=TimeZone.getTimeZone('GMT').getOffset(null); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.NullPointerException:Null argument for TimeZone.getOffset()', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void valuest72() {
        String r;
        try { Object v='-'; v=JSON.serialize(TimeZone.getTimeZone('GMT')); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.JSONException:Type unsupported in JSON: sun.util.calendar.ZoneInfo', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void actionsi01() {
        String r;
        try { Object v='-'; Invocable.Action a=Invocable.Action.createCustomAction('apex','CovW18CA'); a.setInvocationParameter('l','abc'); v=rs(a.invoke()); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=1:true output=3 ;', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void actionsi07() {
        String r;
        try { Object v='-'; Invocable.Action a=Invocable.Action.createCustomAction(null,'x'); v=rs(a.invoke()); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.NullPointerException:Specify a type for the x custom invocable action.', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void actionsi08() {
        String r;
        try { Object v='-'; Invocable.Action a=Invocable.Action.createCustomAction('flow',null); v=rs(a.invoke()); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.NullPointerException:Specify a name for the flow custom invocable action type.', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void actionsi09() {
        String r;
        try { Object v='-'; Invocable.Action a=Invocable.Action.createStandardAction(null); v=rs(a.invoke()); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.NullPointerException:Specify a type for the unknown custom invocable action.', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void actionsi15() {
        String r;
        try { Object v='-'; Invocable.Action a=Invocable.Action.createCustomAction('flow','CovW18CF'); a.setInvocationParameter('txt','q'); v=a; r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=Action:[apiVersion=null, invocations=({txt=q}), invokeFromLightningComponent=false, name=CovW18CF, namespace=null, type=flow, version=null]', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void actionsi18() {
        String r;
        try { Object v='-'; Invocable.Action a=Invocable.Action.createCustomAction('apex','CovW18CB'); a.setInvocationParameter('S','x'); v=rs(a.invoke()); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=1:true r=xnull x=1.5 ;', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void actionsi24() {
        String r;
        try { Object v='-'; Invocable.Action a=Invocable.Action.createCustomAction('apex','Nope'); v=a.invoke()[0].getErrors()[0]; r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=Error:[code=MISSING_RECORD, message=Action name not found: Nope]', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void actionsi30() {
        String r;
        try { Object v='-'; Invocable.Action a=Invocable.Action.createStandardAction('chatterPost'); v=a; r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=Action:[apiVersion=null, invocations=(), invokeFromLightningComponent=false, name=null, namespace=null, type=chatterPost, version=null]', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void actionsf00() {
        String r;
        try { Object v='-'; Flow.Interview i=Flow.Interview.createInterview('CovW18CF',new Map<String,Object>{'num'=>'abc'}); v='created'; r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=created', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void actionsf01() {
        String r;
        try { Object v='-'; Flow.Interview i=Flow.Interview.createInterview('CovW18CF',new Map<String,Object>{'dt'=>'abc'}); i.start(); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.FlowException:Unable to set value for variable \'dt\'. Flow encountered an error when processing and converting between data types. Please check the flow and ensure all data types are matched correctly.', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void actionsf03() {
        String r;
        try { Object v='-'; Flow.Interview i=Flow.Interview.createInterview('CovW18CF',new Map<String,Object>{'flag'=>'abc'}); i.start(); v=i.getVariableValue('flag'); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.FlowException:Unable to set value for variable \'flag\'. Flow encountered an error when processing and converting between data types. Please check the flow and ensure all data types are matched correctly.', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void actionsf05() {
        String r;
        try { Object v='-'; Flow.Interview i=Flow.Interview.createInterview('CovW18CF',new Map<String,Object>{'acc'=>'x'}); i.start(); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.FlowException:Unable to set value for variable \'acc\'. Flow encountered an error when processing and converting between data types. Please check the flow and ensure all data types are matched correctly.', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void actionsf07() {
        String r;
        try { Object v='-'; Flow.Interview.CovW18CF i=new Flow.Interview.CovW18CF(null); i.start(); v=i.getVariableValue('res'); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.NullPointerException:Argument initialValues cannot be null', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void actionsf09() {
        String r;
        try { Object v='-'; v=Flow.Interview.createInterview(null,'CovW18CF',new Map<String,Object>())!=null; r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=true', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void actionsf10() {
        String r;
        try { Object v='-'; v=Flow.Interview.createInterview('c','CovW18CF',new Map<String,Object>())!=null; r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.TypeException:Invalid type: c.CovW18CF', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void actionsf11() {
        String r;
        try { Object v='-'; Flow.Interview.createInterview('CovW18CE',new Map<String,Object>()).start(); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.FlowException:This error occurred when the flow tried to create records: REQUIRED_FIELD_MISSING: Required fields are missing: [LastName]. You can look up ExceptionCode values in the SOAP API Developer Guide.', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void actionsq11() {
        String r;
        try { Object v='-'; Account a=new Account(Name='a'); insert a; QuickAction.QuickActionRequest rq=new QuickAction.QuickActionRequest(); rq.setQuickActionName('Account.CovW18CNew'); rq.setContextId(a.Id); rq.setRecord(new Contact(LastName='L',Title='Mine')); QuickAction.QuickActionResult x=QuickAction.performQuickAction(rq); v=[SELECT Title FROM Contact WHERE Id=:x.getIds()[0]].Title; r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=Mine', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void actionsq13() {
        String r;
        try { Object v='-'; v=QuickAction.describeAvailableQuickActions('global').size()>0; r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.SecurityException:sObject type \'global\' is not supported. If you are attempting to use a custom object, be sure to append the \'__c\' after the entity name. Please reference your WSDL or the describe call for the appropriate names.', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void actionsq15() {
        String r;
        try { Object v='-'; v=QuickAction.performQuickActions(null); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.NullPointerException:Argument 1 cannot be null', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void quickActionsq00() {
        String r;
        try { Object v='-'; String s=''; for(QuickAction.DescribeAvailableQuickActionResult rq:QuickAction.describeAvailableQuickActions('Account')) if(rq.getName().contains('CovW18C')) s+=rq.getName()+'|'+rq.getLabel()+'|'+rq.getType()+'|'+rq.getActionEnumOrId().left(3)+';'; v=s; r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=CovW18CGlob|Glob|Create|09D;Account.CovW18CNew|New Kid|Create|09D;Account.CovW18CUpd|Upd Acc|Update|09D;', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void quickActionsq01() {
        String r;
        try { Object v='-'; String s=''; for(QuickAction.DescribeAvailableQuickActionResult rq:QuickAction.describeAvailableQuickActions('Global')) if(rq.getName().contains('CovW18C')) s+=rq.getName()+'|'+rq.getLabel()+'|'+rq.getType()+';'; v=s; r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=CovW18CGlob|Glob|Create;', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void quickActionsq02() {
        String r;
        try { Object v='-'; v=QuickAction.describeAvailableQuickActions('Bogus').size(); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.SecurityException:sObject type \'Bogus\' is not supported. If you are attempting to use a custom object, be sure to append the \'__c\' after the entity name. Please reference your WSDL or the describe call for the appropriate names.', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void quickActionsq08() {
        String r;
        try { Object v='-'; v=QuickAction.describeQuickActions(new List<String>{'Account.Nope'}); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=()', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void quickActionsq10() {
        String r;
        try { Object v='-'; v=QuickAction.describeQuickActions(null); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.NullPointerException:Argument 1 cannot be null', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void quickActionsq11() {
        String r;
        try { Object v='-'; Account a=new Account(Name='a'); insert a; QuickAction.QuickActionRequest rq=new QuickAction.QuickActionRequest(); rq.setQuickActionName('Account.CovW18CNew'); rq.setContextId(a.Id); rq.setRecord(new Contact(LastName='L')); QuickAction.QuickActionResult x=QuickAction.performQuickAction(rq); Contact c=[SELECT AccountId,Title FROM Contact WHERE Id=:x.getIds()[0]]; v=qr(x)+' '+(c.AccountId==a.Id)+c.Title; r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=true true Done it c 1 trueBoss', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void quickActionsq12() {
        String r;
        try { Object v='-'; Account a=new Account(Name='a'); insert a; QuickAction.QuickActionRequest rq=new QuickAction.QuickActionRequest(); rq.setQuickActionName('Account.CovW18CUpd'); rq.setContextId(a.Id); rq.setRecord(new Account(Name='b')); v=qr(QuickAction.performQuickAction(rq))+' '+[SELECT Name FROM Account WHERE Id=:a.Id].Name; r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=true false Account edited. nc 1 b', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void quickActionsq13() {
        String r;
        try { Object v='-'; Account a=new Account(Name='a'); insert a; QuickAction.QuickActionRequest rq=new QuickAction.QuickActionRequest(); rq.setQuickActionName('CovW18CGlob'); rq.setContextId(null); rq.setRecord(new Contact(LastName='L')); v=qr(QuickAction.performQuickAction(rq)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=true true Contact created. nc 1', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void quickActionsq21() {
        String r;
        try { Object v='-'; v=QuickAction.performQuickAction(null); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.NullPointerException:Argument 1 cannot be null', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void quickActionsq25() {
        String r;
        try { Object v='-'; Account a=new Account(Name='a'); insert a; v=QuickAction.retrieveQuickActionTemplates(new List<String>{'Account.CovW18CNew'},a.Id).size(); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=1', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void quickActionsq27() {
        String r;
        try { Object v='-'; v=String.valueOf(new QuickAction.QuickActionRequest()); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=QuickAction.QuickActionRequest[getContextId=null;getQuickActionName=null;getRecord=null;]', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void metadataAndSearchm00() {
        String r;
        try { Object v='-'; Metadata.CustomMetadata m=(Metadata.CustomMetadata)Metadata.Operations.retrieve(Metadata.MetadataType.CustomMetadata,new List<String>{'CovW18CM.One'})[0]; String s=m.fullName+'|'+m.label+'|'+m.description+'|'+m.protected_x; for(Metadata.CustomMetadataValue x:m.values) s+=' '+x.field+'='+x.value+(x.value instanceof Decimal?'D':''); v=s; r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=CovW18CM.One|One L|desc|false E__c=null N__c=3.5D T__c=tv', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void metadataAndSearchm02() {
        String r;
        try { Object v='-'; v=Metadata.Operations.retrieve(Metadata.MetadataType.CustomMetadata,new List<String>{'CovW18CM__mdt.One'}).size(); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=1', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void metadataAndSearchm03() {
        String r;
        try { Object v='-'; v=Metadata.Operations.retrieve(Metadata.MetadataType.CustomMetadata,new List<String>{'CovW18CM.Nope'}); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=()', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void metadataAndSearchm05() {
        String r;
        try { Object v='-'; v=Metadata.Operations.retrieve(Metadata.MetadataType.CustomMetadata,new List<String>()); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.TypeException:Error retrieving metadata for entities of type: CustomMetadata. Error message: type and fullNames must be specified for items to read', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void metadataAndSearchm08() {
        String r;
        try { Object v='-'; v=Metadata.Operations.retrieve(null,new List<String>{'a.b'}); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.TypeException:Error retrieving metadata for entities of type: null. Error message: type and fullNames must be specified for items to read', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void metadataAndSearchm12() {
        String r;
        try { Object v='-'; v=Metadata.Operations.enqueueDeployment(null,null); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.NullPointerException:Deploy container is null', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void metadataAndSearchm14() {
        String r;
        try { Object v='-'; v=new Metadata.DeployContainer(); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=DeployContainer:[components={}]', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void metadataAndSearchm20() {
        String r;
        try { Object v='-'; Metadata.DeployContainer c=new Metadata.DeployContainer(); c.addMetadata(null); v=c.getMetadata(); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.NullPointerException:Cannot add null in deploy container', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void metadataAndSearchm21() {
        String r;
        try { Object v='-'; Metadata.DeployContainer c=new Metadata.DeployContainer(); Metadata.CustomMetadata m=new Metadata.CustomMetadata(); m.fullName='a.b'; c.addMetadata(m); c.addMetadata(m); v=c.getMetadata().size()+' '+c.removeMetadataByFullName('A.B')+' '+c.removeMetadataByFullName('a.b')+' '+c.getMetadata().size(); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=1 false true 0', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void metadataAndSearchm29() {
        String r;
        try { Object v='-'; v=new Metadata.CustomMetadataValue(); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=CustomMetadataValue:[field=null, value=null]', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void metadataAndSearchs00() {
        String r;
        try { Object v='-'; v=Search.query(null); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.NullPointerException:Argument 1 cannot be null', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void metadataAndSearchs01() {
        String r;
        try { Object v='-'; v=Search.query(''); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.QueryException:Entities should be explictly specified in SOSL call in Apex', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void metadataAndSearchs02() {
        String r;
        try { Object v='-'; v=Search.query('bogus'); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.QueryException:unexpected token: bogus', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void metadataAndSearchs03() {
        String r;
        try { Object v='-'; v=Search.find(null); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.NullPointerException:Argument 1 cannot be null', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void metadataAndSearchs04() {
        String r;
        try { Object v='-'; v=Search.find(''); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.QueryException:Entities should be explictly specified in SOSL call in Apex', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void metadataAndSearchs05() {
        String r;
        try { Object v='-'; Contact c=new Contact(LastName='Zed',Email='z@x.com'); insert c; Account a=new Account(Name='Zed'); insert a; Test.setFixedSearchResults(new List<Id>{c.Id,a.Id}); v=String.valueOf(Search.query('FIND {zed}')).replaceAll('0[0-9A-Za-z]{17}','ID'); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.QueryException:Entities should be explictly specified in SOSL call in Apex', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void metadataAndSearchs13() {
        String r;
        try { Object v='-'; Contact c=new Contact(LastName='Zed',Email='z@x.com'); insert c; Account a=new Account(Name='Zed'); insert a; Test.setFixedSearchResults(new List<Id>{c.Id,a.Id}); v=String.valueOf(Search.query('FIND zed RETURNING Contact')).replaceAll('0[0-9A-Za-z]{17}','ID'); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.QueryException:expecting a string literal, found \'zed\'', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void metadataAndSearchs15() {
        String r;
        try { Object v='-'; Contact c=new Contact(LastName='Zed',Email='z@x.com'); insert c; Account a=new Account(Name='Zed'); insert a; Test.setFixedSearchResults(new List<Id>{c.Id,a.Id}); v=String.valueOf(Search.query('FIND {zed} IN FOO FIELDS RETURNING Contact')).replaceAll('0[0-9A-Za-z]{17}','ID'); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.SearchException:Invalid IN fields group: FOO', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void metadataAndSearchs16() {
        String r;
        try { Object v='-'; Contact c=new Contact(LastName='Zed',Email='z@x.com'); insert c; Account a=new Account(Name='Zed'); insert a; Test.setFixedSearchResults(new List<Id>{c.Id,a.Id}); v=String.valueOf(Search.query('FIND {zed} RETURNING Contact, Contact')).replaceAll('0[0-9A-Za-z]{17}','ID'); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=((Contact:{Id=ID}))', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void metadataAndSearchs18() {
        String r;
        try { Object v='-'; Contact c=new Contact(LastName='Zed',Email='z@x.com'); insert c; Account a=new Account(Name='Zed'); insert a; Test.setFixedSearchResults(new List<Id>{c.Id,a.Id}); v=String.valueOf(Search.query('FIND {zed} RETURNING Contact LIMIT 3000')).replaceAll('0[0-9A-Za-z]{17}','ID'); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.QueryException:maximum limit of search results is 2000', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void metadataAndSearchs20() {
        String r;
        try { Object v='-'; Contact c=new Contact(LastName='Zed',Email='z@x.com'); insert c; Account a=new Account(Name='Zed'); insert a; Test.setFixedSearchResults(new List<Id>{c.Id,a.Id}); v=String.valueOf(Search.query('FIND {zed} WITH SNIPPET RETURNING Contact')).replaceAll('0[0-9A-Za-z]{17}','ID'); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.QueryException:unexpected token: \'RETURNING\'', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void metadataAndSearchs24() {
        String r;
        try { Object v='-'; Contact c=new Contact(LastName='Zed',Email='z@x.com'); insert c; Account a=new Account(Name='Zed'); insert a; Test.setFixedSearchResults(new List<Id>{c.Id,a.Id}); v=String.valueOf(Search.query('FIND {zed} RETURNING Contact UPDATE TRACKING')).replaceAll('0[0-9A-Za-z]{17}','ID'); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.QueryException:Only KnowledgeArticle and KnowledgeArticleVersion support UPDATE TRACKING.', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void metadataAndSearchs27() {
        String r;
        try { Object v='-'; Contact c=new Contact(LastName='Zed',Email='z@x.com'); insert c; Account a=new Account(Name='Zed'); insert a; Test.setFixedSearchResults(new List<Id>{c.Id,a.Id}); v=String.valueOf(Search.query('FIND {zed} RETURNING Contact(LastName OFFSET 1 LIMIT 1)')).replaceAll('0[0-9A-Za-z]{17}','ID'); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.QueryException:expecting a right parentheses, found \'LIMIT\'', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void metadataAndSearchk31() {
        String r;
        try { Object v='-'; v=new ConnectApi.TextSegmentInput(); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=ConnectApi.TextSegmentInput[text=null]', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void metadataAndSearchk38() {
        String r;
        try { Object v='-'; v=new ConnectApi.FeedItemInput()==new ConnectApi.FeedItemInput(); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=true', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void metadataAndSearchk40() {
        String r;
        try { Object v='-'; v=new ConnectApi.BinaryInput(Blob.valueOf('a'),'image/png','a.png'); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=[blobValue=Blob[1], contentType=image/png, filename=a.png]', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void connectApik10() {
        String r;
        try { Object v='-'; v=ConnectApi.RecordUi.getPicklistValuesByRecordType(null,'012000000000000AAA'); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!ConnectApi.ConnectApiException:Parameter required: objectApiName', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void connectApik11() {
        String r;
        try { Object v='-'; v=ConnectApi.RecordUi.getPicklistValuesByRecordType('Account',null); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!ConnectApi.ConnectApiException:Parameter required: recordTypeId', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void connectApik12() {
        String r;
        try { Object v='-'; v=ConnectApi.RecordUi.getPicklistValuesByRecordType('Account','abc'); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!ConnectApi.ConnectApiException:Illegal value for parameter: \'recordTypeId\': abc', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void connectApik21() {
        String r;
        try { Object v='-'; v=new ConnectApi.PicklistValue()==new ConnectApi.PicklistValue(); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=true', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void connectApik22() {
        String r;
        try { Object v='-'; ConnectApi.TextSegmentInput a=new ConnectApi.TextSegmentInput(); a.text='x'; ConnectApi.TextSegmentInput b=new ConnectApi.TextSegmentInput(); b.text='x'; v=(a==b)+' '+(a.hashCode()==b.hashCode())+' '+a; r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=true true ConnectApi.TextSegmentInput[text=x]', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void connectApik23() {
        String r;
        try { Object v='-'; ConnectApi.MessageBodyInput m=new ConnectApi.MessageBodyInput(); m.messageSegments=new List<ConnectApi.MessageSegmentInput>{new ConnectApi.TextSegmentInput()}; v=m; r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=ConnectApi.MessageBodyInput[messageSegments=(ConnectApi.TextSegmentInput[text=null])]', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void filess00() {
        String r;
        try { Object v='-'; User u=std(); ContentVersion c=file(); Id d=c.ContentDocumentId; insert new ContentDocumentLink(ContentDocumentId=d,LinkedEntityId=u.Id,ShareType='V'); System.runAs(u){ v=dr(Database.delete(d,false)); } r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=INSUFFICIENT_ACCESS_OR_READONLY:insufficient access rights on object id', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void filess05() {
        String r;
        try { Object v='-'; User u=std(); ContentVersion c=file(); Id d=c.ContentDocumentId; insert new ContentDocumentLink(ContentDocumentId=d,LinkedEntityId=u.Id,ShareType='V'); System.runAs(u){ v=sr(Database.update(new ContentDocument(Id=d,Title='x'),false)); } r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=INSUFFICIENT_ACCESS_OR_READONLY:You do not have the level of access necessary to perform the operation you requested. Please contact the owner of the record or your administrator if access is necessary.()', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void filess06() {
        String r;
        try { Object v='-'; User u=std(); ContentVersion c=file(); Id d=c.ContentDocumentId; insert new ContentDocumentLink(ContentDocumentId=d,LinkedEntityId=u.Id,ShareType='C'); System.runAs(u){ v=sr(Database.update(new ContentDocument(Id=d,Title='x'),false)); } r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=ok', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void filess08() {
        String r;
        try { Object v='-'; User u=std(); ContentVersion c=file(); Id d=c.ContentDocumentId; insert new ContentDocumentLink(ContentDocumentId=d,LinkedEntityId=u.Id,ShareType='V'); System.runAs(u){ v=sr(Database.insert(new ContentVersion(ContentDocumentId=d,PathOnClient='b.txt',VersionData=Blob.valueOf('x')),false)); } r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=INSUFFICIENT_ACCESS_ON_CROSS_REFERENCE_ENTITY:You do not have the level of access necessary to perform the operation you requested. Please contact the owner of the record or your administrator if access is necessary.()', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void filess11() {
        String r;
        try { Object v='-'; User u=std(); ContentVersion c=file(); Id d=c.ContentDocumentId; System.runAs(u){ v=[SELECT COUNT() FROM ContentDocument WHERE Id=:d]+' '+[SELECT COUNT() FROM ContentVersion WHERE Id=:c.Id]+' '+[SELECT COUNT() FROM ContentDocumentLink WHERE ContentDocumentId=:d]; } r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=0 0 1', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void filess12() {
        String r;
        try { Object v='-'; User u=std(); ContentVersion c=file(); Id d=c.ContentDocumentId; Account a=new Account(Name='a'); insert a; insert new ContentDocumentLink(ContentDocumentId=d,LinkedEntityId=a.Id,ShareType='V'); System.runAs(u){ v=[SELECT COUNT() FROM ContentDocument WHERE Id=:d]+' '+[SELECT COUNT() FROM ContentVersion WHERE Id=:c.Id]+' '+[SELECT COUNT() FROM ContentDocumentLink WHERE ContentDocumentId=:d]; } r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=1 1 2', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void filess17() {
        String r;
        try { Object v='-'; User u=std(); ContentVersion c=file(); Id d=c.ContentDocumentId; insert new ContentDocumentLink(ContentDocumentId=d,LinkedEntityId=u.Id,ShareType='V'); System.runAs(u){ v=dr(Database.delete(d,false,AccessLevel.SYSTEM_MODE)); } r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=INSUFFICIENT_ACCESS_OR_READONLY:insufficient access rights on object id', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void filesw05() {
        String r;
        try { Object v='-'; User u=std(); ContentWorkspace w=new ContentWorkspace(Name='CovW18CLib'); System.runAs(new User(Id=UserInfo.getUserId())){insert w;} ContentVersion c=new ContentVersion(Title='T',PathOnClient='a.txt',VersionData=Blob.valueOf('hello'),FirstPublishLocationId=w.Id); insert c; Id d=[SELECT ContentDocumentId FROM ContentVersion WHERE Id=:c.Id].ContentDocumentId; System.runAs(u){ v=[SELECT COUNT() FROM ContentWorkspace WHERE Id=:w.Id]+' '+[SELECT COUNT() FROM ContentDocument WHERE Id=:d]; } r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=0 0', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void filesw06() {
        String r;
        try { Object v='-'; User u=std(); ContentWorkspace w=new ContentWorkspace(Name='CovW18CLib'); System.runAs(new User(Id=UserInfo.getUserId())){insert w;} ContentVersion c=new ContentVersion(Title='T',PathOnClient='a.txt',VersionData=Blob.valueOf('hello'),FirstPublishLocationId=w.Id); insert c; Id d=[SELECT ContentDocumentId FROM ContentVersion WHERE Id=:c.Id].ContentDocumentId; System.runAs(new User(Id=UserInfo.getUserId())){insert new ContentWorkspaceMember(ContentWorkspaceId=w.Id,MemberId=u.Id,ContentWorkspacePermissionId=[SELECT Id FROM ContentWorkspacePermission WHERE Name='Viewer'].Id);} System.runAs(u){ v=[SELECT COUNT() FROM ContentWorkspace WHERE Id=:w.Id]+' '+[SELECT COUNT() FROM ContentDocument WHERE Id=:d]+' '+dr(Database.delete(d,false)); } r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=1 1 INSUFFICIENT_ACCESS_OR_READONLY:insufficient access rights on object id', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void filesw08() {
        String r;
        try { Object v='-'; User u=std(); ContentWorkspace w=new ContentWorkspace(Name='CovW18CLib'); System.runAs(new User(Id=UserInfo.getUserId())){insert w;} ContentVersion c=new ContentVersion(Title='T',PathOnClient='a.txt',VersionData=Blob.valueOf('hello'),FirstPublishLocationId=w.Id); insert c; Id d=[SELECT ContentDocumentId FROM ContentVersion WHERE Id=:c.Id].ContentDocumentId; System.runAs(new User(Id=UserInfo.getUserId())){insert new ContentWorkspaceMember(ContentWorkspaceId=w.Id,MemberId=u.Id,ContentWorkspacePermissionId=[SELECT Id FROM ContentWorkspacePermission WHERE Name='Library Administrator'].Id);} System.runAs(u){ v=dr(Database.delete(d,false)); } r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=ok', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void filesw09() {
        String r;
        try { Object v='-'; User u=std(); ContentWorkspace w=new ContentWorkspace(Name='CovW18CLib'); System.runAs(new User(Id=UserInfo.getUserId())){insert w;} ContentVersion c=new ContentVersion(Title='T',PathOnClient='a.txt',VersionData=Blob.valueOf('hello'),FirstPublishLocationId=w.Id); insert c; Id d=[SELECT ContentDocumentId FROM ContentVersion WHERE Id=:c.Id].ContentDocumentId; System.runAs(new User(Id=UserInfo.getUserId())){insert new ContentWorkspaceMember(ContentWorkspaceId=w.Id,MemberId=u.Id,ContentWorkspacePermissionId=[SELECT Id FROM ContentWorkspacePermission WHERE Name='Author'].Id);} System.runAs(u){ v=sr(Database.update(new ContentDocument(Id=d,Title='x'),false)); } r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=ok', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void filesw10() {
        String r;
        try { Object v='-'; User u=std(); ContentWorkspace w=new ContentWorkspace(Name='CovW18CLib'); System.runAs(new User(Id=UserInfo.getUserId())){insert w;} ContentVersion c=new ContentVersion(Title='T',PathOnClient='a.txt',VersionData=Blob.valueOf('hello'),FirstPublishLocationId=w.Id); insert c; Id d=[SELECT ContentDocumentId FROM ContentVersion WHERE Id=:c.Id].ContentDocumentId; System.runAs(new User(Id=UserInfo.getUserId())){insert new ContentWorkspaceMember(ContentWorkspaceId=w.Id,MemberId=u.Id,ContentWorkspacePermissionId=[SELECT Id FROM ContentWorkspacePermission WHERE Name='Viewer'].Id);} System.runAs(u){ v=sr(Database.update(new ContentDocument(Id=d,Title='x'),false)); } r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=INSUFFICIENT_ACCESS_OR_READONLY:You do not have the level of access necessary to perform the operation you requested. Please contact the owner of the record or your administrator if access is necessary.()', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void filesw11() {
        String r;
        try { Object v='-'; User u=std(); ContentWorkspace w=new ContentWorkspace(Name='CovW18CLib'); System.runAs(new User(Id=UserInfo.getUserId())){insert w;} System.runAs(new User(Id=UserInfo.getUserId())){insert new ContentWorkspaceMember(ContentWorkspaceId=w.Id,MemberId=u.Id,ContentWorkspacePermissionId=[SELECT Id FROM ContentWorkspacePermission WHERE Name='Viewer'].Id);} System.runAs(u){ v=sr(Database.insert(new ContentVersion(Title='T',PathOnClient='a.txt',VersionData=Blob.valueOf('h'),FirstPublishLocationId=w.Id),false)); } r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=INVALID_ID_FIELD:You must specify a FirstPublishLocation where you have publish permission.(FirstPublishLocationId)', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void filesw14() {
        String r;
        try { Object v='-'; ContentWorkspace w=new ContentWorkspace(Name='CovW18CLib'); System.runAs(new User(Id=UserInfo.getUserId())){insert w;} v=sr(Database.insert(new ContentWorkspace(Name='CovW18CLib'),false)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=DUPLICATE_VALUE:Another library already has this name. Enter a unique name.()', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void filesw15() {
        String r;
        try { Object v='-'; v=sr(Database.insert(new ContentWorkspace(),false)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=FIELD_INTEGRITY_EXCEPTION:Invalid name(Name)', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void filesw18() {
        String r;
        try { Object v='-'; User u=std(); ContentWorkspace w=new ContentWorkspace(Name='CovW18CLib'); System.runAs(new User(Id=UserInfo.getUserId())){insert w;} System.runAs(new User(Id=UserInfo.getUserId())){insert new ContentWorkspaceMember(ContentWorkspaceId=w.Id,MemberId=u.Id,ContentWorkspacePermissionId=[SELECT Id FROM ContentWorkspacePermission WHERE Name='Viewer'].Id);} v=[SELECT MemberType FROM ContentWorkspaceMember WHERE MemberId=:u.Id].MemberType; r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=U', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void filesw19() {
        String r;
        try { Object v='-'; ContentWorkspacePermission p=new ContentWorkspacePermission(Name='CovW18CP',PermissionsDeleteContent=true); insert p; p=[SELECT Type,PermissionsAddContent,PermissionsDeleteContent FROM ContentWorkspacePermission WHERE Id=:p.Id]; v=p.Type+' '+p.PermissionsAddContent; r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=Custom false', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void filesc16() {
        String r;
        try { Object v='-'; ContentVersion c=file(); Id d=c.ContentDocumentId; v=sr(Database.insert(new ContentVersion(ContentDocumentId=d,PathOnClient='b.pdf',VersionData=Blob.valueOf('zz'),FirstPublishLocationId=UserInfo.getUserId()),false)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=INVALID_ID_FIELD:FirstPublishLocation can only be set for the first version of a document.(FirstPublishLocationId)', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void filesc20() {
        String r;
        try { Object v='-'; ContentVersion c=file(); Id d=c.ContentDocumentId; Account a=new Account(Name='a'); insert a; v=sr(Database.insert(new ContentDocumentLink(ContentDocumentId=d,LinkedEntityId=a.Id,ShareType='X'),false)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=INVALID_OR_NULL_FOR_RESTRICTED_PICKLIST:Share Type: bad value for restricted picklist field: X(ShareType)', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void filesc23() {
        String r;
        try { Object v='-'; ContentVersion c=file(); Id d=c.ContentDocumentId; User u=std(); v=sr(Database.insert(new ContentDocumentLink(ContentDocumentId=d,LinkedEntityId=u.Id,ShareType='I'),false)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=INSUFFICIENT_ACCESS_OR_READONLY:Invalid sharing type I(ShareType)', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void filesc29() {
        String r;
        try { Object v='-'; ContentVersion c=file(); Id d=c.ContentDocumentId; User u=std(); update new ContentDocument(Id=d,OwnerId=u.Id); String s=String.valueOf([SELECT OwnerId FROM ContentVersion WHERE Id=:c.Id].OwnerId==u.Id); for(ContentDocumentLink l:[SELECT LinkedEntityId,ShareType FROM ContentDocumentLink WHERE ContentDocumentId=:d]) s+=' '+(l.LinkedEntityId==u.Id)+l.ShareType; v=s; r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=true trueI', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void filesc32() {
        String r;
        try { Object v='-'; ContentVersion c=file(); Id d=c.ContentDocumentId; v=sr(Database.update(new ContentDocument(Id=d,Title=null),false)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=REQUIRED_FIELD_MISSING:Required fields are missing: [Title](Title)', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void filesc34() {
        String r;
        try { Object v='-'; ContentVersion c=file(); Id d=c.ContentDocumentId; v=sr(Database.insert(new ContentDistribution(ContentVersionId=c.Id),false)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=FIELD_INTEGRITY_EXCEPTION:A name must be specified.(Name)', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void filesc36() {
        String r;
        try { Object v='-'; ContentVersion c=file(); Id d=c.ContentDocumentId; v=sr(Database.insert(new ContentVersion(Title='t',PathOnClient='a.txt',VersionData=Blob.valueOf('a'),Origin='X'),false)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=INVALID_OR_NULL_FOR_RESTRICTED_PICKLIST:Content Origin: bad value for restricted picklist field: X(Origin)', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void fileRulesc00() {
        String r;
        try { Object v='-'; ContentVersion c=new ContentVersion(Title='t'); Database.SaveResult x=Database.insert(c,false); v=sr(x); if(x.isSuccess()){c=[SELECT Title,FileType,FileExtension,ContentSize,PathOnClient FROM ContentVersion WHERE Id=:c.Id]; v=c.Title+'|'+c.FileType+'|'+c.FileExtension+'|'+c.ContentSize+'|'+c.PathOnClient;} r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=FIELD_INTEGRITY_EXCEPTION:One of these fields must be set: PathOnClient, ContentUrl.()', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void fileRulesc02() {
        String r;
        try { Object v='-'; ContentVersion c=new ContentVersion(Title='t',PathOnClient='a.txt'); Database.SaveResult x=Database.insert(c,false); v=sr(x); if(x.isSuccess()){c=[SELECT Title,FileType,FileExtension,ContentSize,PathOnClient FROM ContentVersion WHERE Id=:c.Id]; v=c.Title+'|'+c.FileType+'|'+c.FileExtension+'|'+c.ContentSize+'|'+c.PathOnClient;} r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=REQUIRED_FIELD_MISSING:Required fields are missing: [VersionData](VersionData)', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void fileRulesc07() {
        String r;
        try { Object v='-'; ContentVersion c=new ContentVersion(Title='t',PathOnClient='a.txt',VersionData=Blob.valueOf('')); Database.SaveResult x=Database.insert(c,false); v=sr(x); if(x.isSuccess()){c=[SELECT Title,FileType,FileExtension,ContentSize,PathOnClient FROM ContentVersion WHERE Id=:c.Id]; v=c.Title+'|'+c.FileType+'|'+c.FileExtension+'|'+c.ContentSize+'|'+c.PathOnClient;} r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=REQUIRED_FIELD_MISSING:Required fields are missing: [VersionData](VersionData)', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void fileRulesk04() {
        String r;
        try { Object v='-'; ContentVersion c=file(); Id d=c.ContentDocumentId; v=sr(Database.insert(new ContentDocumentLink(ContentDocumentId=d,LinkedEntityId=UserInfo.getOrganizationId(),ShareType='I',Visibility='AllUsers'),false)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=INSUFFICIENT_ACCESS_OR_READONLY:Invalid sharing type I(ShareType)', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void fileRulesk11() {
        String r;
        try { Object v='-'; ContentVersion c=file(); Id d=c.ContentDocumentId; v=sr(Database.insert(new ContentVersion(Title='t',PathOnClient='a.txt',VersionData=Blob.valueOf('a'),SharingPrivacy='X'),false)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=INVALID_OR_NULL_FOR_RESTRICTED_PICKLIST:File Privacy on Records: bad value for restricted picklist field: X(SharingPrivacy)', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void fileRulesk12() {
        String r;
        try { Object v='-'; ContentVersion c=file(); Id d=c.ContentDocumentId; v=sr(Database.update(new ContentVersion(Id=c.Id,Title=null),false)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=REQUIRED_FIELD_MISSING:Required fields are missing: [Title](Title)', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void fileRulesk13() {
        String r;
        try { Object v='-'; ContentVersion c=file(); Id d=c.ContentDocumentId; User u=std(); update new ContentVersion(Id=c.Id,OwnerId=u.Id); v=([SELECT OwnerId FROM ContentDocument WHERE Id=:d].OwnerId==u.Id); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=true', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void fileRulesk17() {
        String r;
        try { Object v='-'; ContentVersion c=file(); Id d=c.ContentDocumentId; v=sr(Database.insert(new ContentVersion(Title='t',PathOnClient='a.txt',VersionData=Blob.valueOf('a'),ContentDocumentId='069000000000001'),false)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=INVALID_CROSS_REFERENCE_KEY:invalid cross reference id()', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void fileRulesk18() {
        String r;
        try { Object v='-'; ContentVersion c=file(); Id d=c.ContentDocumentId; Account a=new Account(Name='a'); insert a; insert new ContentDocumentLink(ContentDocumentId=d,LinkedEntityId=a.Id,ShareType='V'); v=sr(Database.update(new ContentDocumentLink(Id=[SELECT Id FROM ContentDocumentLink WHERE LinkedEntityId=:a.Id].Id,ShareType='C'),false)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=INSUFFICIENT_ACCESS_OR_READONLY:The sharing type cannot be updated because updates are not currently supported for the linked Entity type.(ShareType)', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void fileRulesk20() {
        String r;
        try { Object v='-'; ContentVersion c=file(); Id d=c.ContentDocumentId; ContentDistribution x=new ContentDistribution(Name='n',ContentVersionId=c.Id); insert x; delete new ContentDocument(Id=d); v=[SELECT COUNT() FROM ContentDistribution WHERE Id=:x.Id]; r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=0', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void fileRuless03() {
        String r;
        try { Object v='-'; User u=std(); ContentVersion c=file(); Id d=c.ContentDocumentId; insert new ContentDocumentLink(ContentDocumentId=d,LinkedEntityId=UserInfo.getOrganizationId(),ShareType='C'); System.runAs(u){ v=sr(Database.update(new ContentDocument(Id=d,Title='x'),false)); } r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=ok', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void fileRuless05() {
        String r;
        try { Object v='-'; User u=std(); ContentVersion c=file(); Id d=c.ContentDocumentId; delete new ContentDocument(Id=d); System.runAs(u){ v=Database.undelete(d,false).isSuccess(); } r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=false', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void fileRulesm01() {
        String r;
        try { Object v='-'; Metadata.DeployContainer c=new Metadata.DeployContainer(); Metadata.CustomMetadata m=new Metadata.CustomMetadata(); c.addMetadata(m); c.addMetadata(new Metadata.CustomMetadata()); v=c.getMetadata().size()+' '+c.removeMetadata(m); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=2 true', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void fileRulesm02() {
        String r;
        try { Object v='-'; Metadata.DeployContainer c=new Metadata.DeployContainer(); Metadata.CustomMetadata m=new Metadata.CustomMetadata(); m.fullName='a.b'; c.addMetadata(m); Metadata.CustomMetadata n=new Metadata.CustomMetadata(); n.fullName='a.b'; v=c.removeMetadata(n); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=false', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void fileRulesm03() {
        String r;
        try { Object v='-'; Metadata.CustomMetadata m=(Metadata.CustomMetadata)Metadata.Operations.retrieve(Metadata.MetadataType.CustomMetadata,new List<String>{'covw18cm.one'})[0]; v=m.fullName; r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=covw18cm.one', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void fileEdgesn00() {
        String r;
        try { Object v='-'; ContentVersion c=file(); Id d=c.ContentDocumentId; v=Database.queryWithBinds('SELECT Name FROM ContentVersion WHERE Id = :recordId',new Map<String,Object>{'recordId'=>c.Id},AccessLevel.USER_MODE); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.QueryException:No such column \'Name\' on entity \'ContentVersion\'. If you are attempting to use a custom field, be sure to append the \'__c\' after the custom field name. Please reference your WSDL or the describe call for the appropriate names.', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void fileEdgesn02() {
        String r;
        try { Object v='-'; ContentVersion c=file(); Id d=c.ContentDocumentId; v=Database.query('SELECT Name FROM ContentDocument'); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.QueryException:No such column \'Name\' on entity \'ContentDocument\'. If you are attempting to use a custom field, be sure to append the \'__c\' after the custom field name. Please reference your WSDL or the describe call for the appropriate names.', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void fileEdgesn03() {
        String r;
        try { Object v='-'; ContentVersion c=file(); Id d=c.ContentDocumentId; v=Database.query('SELECT Name FROM ContentDocumentLink WHERE ContentDocumentId=:d'); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('!System.QueryException:No such column \'Name\' on entity \'ContentDocumentLink\'. If you are attempting to use a custom field, be sure to append the \'__c\' after the custom field name. Please reference your WSDL or the describe call for the appropriate names.', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void fileEdgesn07() {
        String r;
        try { Object v='-'; ContentVersion c=file(); Id d=c.ContentDocumentId; v=sr(Database.insert(new ContentVersion(ContentDocumentId=d,VersionData=Blob.valueOf('a')),false)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=FIELD_INTEGRITY_EXCEPTION:One of these fields must be set: PathOnClient, ContentUrl.()', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void fileEdgesn08() {
        String r;
        try { Object v='-'; ContentVersion c=file(); Id d=c.ContentDocumentId; v=sr(Database.insert(new ContentVersion(Title='t',ContentUrl='https://x.com',VersionData=Blob.valueOf('a')),false)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=FIELD_INTEGRITY_EXCEPTION:You cannot set both of these fields: VersionData ContentUrl.()', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void fileEdgesn09() {
        String r;
        try { Object v='-'; ContentVersion c=file(); Id d=c.ContentDocumentId; v=sr(Database.insert(new ContentVersion(Title='t',PathOnClient='a.txt',ContentUrl='https://x.com'),false)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=FIELD_INTEGRITY_EXCEPTION:One of these fields must be set: PathOnClient, ContentUrl.()', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void fileEdgesn14() {
        String r;
        try { Object v='-'; ContentVersion c=file(); Id d=c.ContentDocumentId; v=sr(Database.update(new ContentDocument(Id=d,SharingOption='X'),false)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=INVALID_OR_NULL_FOR_RESTRICTED_PICKLIST:Prevent others from sharing and unsharing: bad value for restricted picklist field: X(SharingOption)', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void fileEdgesn15() {
        String r;
        try { Object v='-'; ContentVersion c=file(); Id d=c.ContentDocumentId; v=sr(Database.update(new ContentVersion(Id=c.Id,SharingPrivacy='X'),false)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=INVALID_OR_NULL_FOR_RESTRICTED_PICKLIST:File Privacy on Records: bad value for restricted picklist field: X(SharingPrivacy)', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void fileEdgesn17() {
        String r;
        try { Object v='-'; ContentVersion c=file(); Id d=c.ContentDocumentId; User u=std(); ContentVersion n=new ContentVersion(ContentDocumentId=d,PathOnClient='b.txt',VersionData=Blob.valueOf('a')); insert n; update new ContentDocument(Id=d,OwnerId=u.Id); v=([SELECT OwnerId FROM ContentVersion WHERE Id=:c.Id].OwnerId==u.Id)+' '+([SELECT FirstPublishLocationId FROM ContentVersion WHERE Id=:c.Id].FirstPublishLocationId==u.Id); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=false false', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void fileEdgesn18() {
        String r;
        try { Object v='-'; ContentVersion c=file(); Id d=c.ContentDocumentId; User u=std(); insert new ContentDocumentLink(ContentDocumentId=d,LinkedEntityId=u.Id,ShareType='V'); update new ContentDocument(Id=d,OwnerId=u.Id); String s=''; for(ContentDocumentLink l:[SELECT LinkedEntityId,ShareType FROM ContentDocumentLink WHERE ContentDocumentId=:d]) s+=' '+(l.LinkedEntityId==u.Id)+l.ShareType; v=s; r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('= trueI', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void fileEdgesn19() {
        String r;
        try { Object v='-'; ContentVersion c=file(); Id d=c.ContentDocumentId; ContentDistribution x=new ContentDistribution(Name='n',ContentVersionId=c.Id); insert x; delete new ContentDocument(Id=d); undelete new ContentDocument(Id=d); v=[SELECT COUNT() FROM ContentDistribution WHERE Id=:x.Id]; r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=1', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void fileEdgesn20() {
        String r;
        try { Object v='-'; ContentVersion c=file(); Id d=c.ContentDocumentId; v=sr(Database.insert(new ContentDistribution(Name='n'),false)); r='='+String.valueOf(v); } catch (Exception e) { r='!'+e.getTypeName()+':'+e.getMessage(); }
        System.assertEquals('=FIELD_INTEGRITY_EXCEPTION:The content delivery must be related to a document.(ContentVersionId)', r.replaceAll('\\s+',' ').trim());
    }

    @IsTest static void timeZones() {
        Datetime jan = Datetime.newInstanceGmt(2024, 1, 1, 0, 0, 0), jul = Datetime.newInstanceGmt(2024, 7, 1, 0, 0, 0);
        System.assertEquals('EET EEST', jan.format('z', 'Europe/Kiev') + ' ' + jul.format('z', 'Europe/Kiev'));
        System.assertEquals('NZDT NZST', jan.format('z', 'Pacific/Auckland') + ' ' + jul.format('z', 'Pacific/Auckland'));
        System.assertEquals('GMT IST', jan.format('z', 'Europe/Dublin') + ' ' + jul.format('z', 'Europe/Dublin'));
        System.assertEquals('CET CEST', jan.format('z', 'Europe/Madrid') + ' ' + jul.format('z', 'Europe/Madrid'));
        System.assertEquals('IST', jul.format('z', 'IST'));
        System.assertEquals(19800000, TimeZone.getTimeZone('Asia/Calcutta').getOffset(jul));
        System.assertEquals('GMT', TimeZone.getTimeZone('Pacific Standard Time').getID());
    }

    @IsTest static void newerApiFields() {
        ContentVersion c = file();
        Schema.DescribeFieldResult f = ContentVersion.SObjectType.getDescribe().fields.getMap().get('ContentSizeLong').getDescribe();
        System.assertEquals(Schema.DisplayType.LONG, f.getType());
        System.assert(!f.isCreateable() && !f.isUpdateable());
        System.assertEquals(5L, [SELECT ContentSizeLong FROM ContentVersion WHERE Id = :c.Id].ContentSizeLong);
        System.assertEquals(5L, [SELECT ContentSizeLong FROM ContentDocument WHERE Id = :c.ContentDocumentId].ContentSizeLong);
    }

    @IsTest static void filesHaveNoName() {
        file();
        try { Database.query('SELECT Name FROM ContentVersion'); System.assert(false); }
        catch (QueryException e) { System.assert(e.getMessage().startsWith('No such column \'Name\' on entity \'ContentVersion\''), e.getMessage()); }
    }

    @IsTest static void invocableValidation() {
        Invocable.Action a = Invocable.Action.createCustomAction('apex', 'CovW18CB');
        a.setInvocationParameter('n', 2);
        Invocable.Action.Result r = a.invoke()[0];
        System.assertEquals('REQUIRED_FIELD_MISSING', r.getErrors()[0].getCode());
        System.assertEquals('Missing required input parameter: s', r.getErrors()[0].getMessage());
        a = Invocable.Action.createCustomAction('flow', 'CovW18CF');
        a.setInvocationParameter('nope', 'q');
        System.assertEquals('INVALID_INPUT', a.invoke()[0].getErrors()[0].getCode());
        a = Invocable.Action.createStandardAction('chatterPost');
        System.assertEquals(2, a.invoke()[0].getErrors().size());
        a.setInvocationParameter('text', 'hi');
        a.setInvocationParameter('subjectNameOrId', 'me');
        System.assert(a.invoke()[0].isSuccess());
    }

    @IsTest static void quickActionTemplate() {
        Account a = new Account(Name = 'a');
        insert a;
        QuickAction.QuickActionTemplateResult t = QuickAction.retrieveQuickActionTemplate('Account.CovW18CNew', a.Id);
        System.assertEquals('Boss', ((Contact) t.getDefaultValues()).Title);
        System.assertEquals('QuickAction.QuickActionTemplateResult[getContextId=' + a.Id + ';getDefaultValueFormulas=AggregateResult:{};getDefaultValues=Contact:{Title=Boss};getErrors=null;isSuccess=true;]', String.valueOf(t));
    }

    @IsTest static void fileTypes() {
        List<ContentVersion> l = new List<ContentVersion>();
        for (String e : new List<String>{ 'docm', 'swf', 'yml', 'pdf' }) l.add(new ContentVersion(Title = e, PathOnClient = 'a.' + e, VersionData = Blob.valueOf('hi')));
        insert l;
        Map<String, String> t = new Map<String, String>();
        for (ContentVersion c : [SELECT Title, FileType FROM ContentVersion WHERE Id IN :l]) t.put(c.Title, c.FileType);
        System.assertEquals('WORD_M FLASH UNKNOWN PDF', t.get('docm') + ' ' + t.get('swf') + ' ' + t.get('yml') + ' ' + t.get('pdf'));
    }

    @IsTest static void quickActionFailure() {
        QuickAction.QuickActionRequest rq = new QuickAction.QuickActionRequest();
        rq.setQuickActionName('CovW18CGlob');
        rq.setRecord(new Contact(FirstName = 'x'));
        QuickAction.QuickActionResult r = QuickAction.performQuickAction(rq, false);
        System.assert(!r.isSuccess() && !r.isCreated());
        System.assertEquals(null, r.getIds());
        System.assertEquals(StatusCode.REQUIRED_FIELD_MISSING, r.getErrors()[0].getStatusCode());
        try { QuickAction.performQuickAction(rq); System.assert(false); }
        catch (DmlException e) { System.assert(e.getMessage().startsWith('PerformQuickAction failed. First exception on row 0'), e.getMessage()); }
    }
}
