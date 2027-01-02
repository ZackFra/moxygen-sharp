@IsTest
private class CoverageStandardChildRelationshipTest {
    @IsTest
    static void contactOpportunityAndCaseDescribeChildNames() {
        assertRelationship('Contact', 'Cases', 'Case', 'ContactId');
        assertRelationship('Contact', 'Tasks', 'Task', 'WhoId');
        assertRelationship('Contact', 'Events', 'Event', 'WhoId');
        assertRelationship('Contact', 'OpportunityContactRoles', 'OpportunityContactRole', 'ContactId');
        assertRelationship('Contact', 'AccountContactRelations', 'AccountContactRelation', 'ContactId');
        assertRelationship('Contact', 'AccountContactRoles', 'AccountContactRole', 'ContactId');
        assertRelationship('Contact', 'CaseContactRoles', 'CaseContactRole', 'ContactId');
        assertRelationship('Contact', 'CampaignMembers', 'CampaignMember', 'ContactId');
        assertRelationship('Contact', 'Assets', 'Asset', 'ContactId');

        assertRelationship('Opportunity', 'OpportunityLineItems', 'OpportunityLineItem', 'OpportunityId');
        assertRelationship('Opportunity', 'OpportunityContactRoles', 'OpportunityContactRole', 'OpportunityId');
        assertRelationship('Opportunity', 'OpportunityTeamMembers', 'OpportunityTeamMember', 'OpportunityId');
        assertRelationship('Opportunity', 'OpportunityCompetitors', 'OpportunityCompetitor', 'OpportunityId');
        assertRelationship('Opportunity', 'OpportunityHistories', 'OpportunityHistory', 'OpportunityId');
        assertRelationship('Opportunity', 'Quotes', 'Quote', 'OpportunityId');
        assertRelationship('Opportunity', 'Tasks', 'Task', 'WhatId');
        assertRelationship('Opportunity', 'Events', 'Event', 'WhatId');
        assertRelationship('Opportunity', 'Partners', 'Partner', 'OpportunityId');

        assertRelationship('Case', 'CaseComments', 'CaseComment', 'ParentId');
        assertRelationship('Case', 'CaseContactRoles', 'CaseContactRole', 'CasesId');
        assertRelationship('Case', 'TeamMembers', 'CaseTeamMember', 'ParentId');
        assertRelationship('Case', 'Tasks', 'Task', 'WhatId');
        assertRelationship('Case', 'Events', 'Event', 'WhatId');
        assertRelationship('Case', 'EmailMessages', 'EmailMessage', 'ParentId');
    }

    @IsTest
    static void opportunityLineItemAndQuoteSubqueriesReturnChildren() {
        Account account = new Account(Name = 'Std Child Opp');
        insert account;
        Product2 product = new Product2(Name = 'Std Child Widget', IsActive = true);
        insert product;
        Pricebook2 book = new Pricebook2(Name = 'Std Child Book', IsActive = true);
        insert book;
        insert new PricebookEntry(Pricebook2Id = Test.getStandardPricebookId(), Product2Id = product.Id, UnitPrice = 25, IsActive = true);
        PricebookEntry entry = new PricebookEntry(Pricebook2Id = book.Id, Product2Id = product.Id, UnitPrice = 25, IsActive = true);
        insert entry;
        Opportunity opportunity = new Opportunity(Name = 'Std Child Deal', StageName = 'Prospecting', CloseDate = Date.today(), AccountId = account.Id, Pricebook2Id = book.Id);
        insert opportunity;
        OpportunityLineItem line = new OpportunityLineItem(OpportunityId = opportunity.Id, PricebookEntryId = entry.Id, Quantity = 2, UnitPrice = 25);
        insert line;
        Quote quote = new Quote(Name = 'Std Child Quote', OpportunityId = opportunity.Id, Status = 'Draft');
        insert quote;
        QuoteLineItem quoteLine = new QuoteLineItem(QuoteId = quote.Id, PricebookEntryId = entry.Id, Quantity = 1, UnitPrice = 25);
        insert quoteLine;

        Opportunity found = [SELECT Id, (SELECT Id, Quantity FROM OpportunityLineItems), (SELECT Id FROM Quotes) FROM Opportunity WHERE Id = :opportunity.Id];
        Assert.areEqual(1, found.getSObjects('OpportunityLineItems').size(), 'opportunity line items');
        Assert.areEqual(line.Id, found.getSObjects('OpportunityLineItems')[0].Id, 'opportunity line id');
        Assert.areEqual(1, found.getSObjects('Quotes').size(), 'opportunity quotes');
        Assert.areEqual(quote.Id, found.getSObjects('Quotes')[0].Id, 'quote id');

        Quote storedQuote = [SELECT Id, (SELECT Id FROM QuoteLineItems) FROM Quote WHERE Id = :quote.Id];
        Assert.areEqual(1, storedQuote.getSObjects('QuoteLineItems').size(), 'quote line items');
        Assert.areEqual(quoteLine.Id, storedQuote.getSObjects('QuoteLineItems')[0].Id, 'quote line id');
    }

    @IsTest
    static void contactCasesSubqueryReturnsChildren() {
        Account account = new Account(Name = 'Std Child Contact');
        insert account;
        Contact contact = new Contact(LastName = 'Ng', AccountId = account.Id);
        insert contact;
        Case supportCase = new Case(Subject = 'Contact case', Status = 'New', AccountId = account.Id, ContactId = contact.Id);
        insert supportCase;

        Contact found = [SELECT Id, (SELECT Id, Subject FROM Cases) FROM Contact WHERE Id = :contact.Id];
        Assert.areEqual(1, found.getSObjects('Cases').size(), 'contact cases');
        Assert.areEqual(supportCase.Id, found.getSObjects('Cases')[0].Id, 'contact case id');
        Assert.areEqual('Contact case', found.getSObjects('Cases')[0].get('Subject'), 'contact case subject');
    }

    @IsTest
    static void caseCommentsSubqueryReturnsChildren() {
        Case supportCase = new Case(Subject = 'Comment case', Status = 'New');
        insert supportCase;
        CaseComment comment = new CaseComment(ParentId = supportCase.Id, CommentBody = 'Looking');
        insert comment;

        Case found = [SELECT Id, (SELECT Id, CommentBody FROM CaseComments) FROM Case WHERE Id = :supportCase.Id];
        Assert.areEqual(1, found.getSObjects('CaseComments').size(), 'case comments');
        Assert.areEqual(comment.Id, found.getSObjects('CaseComments')[0].Id, 'case comment id');
        Assert.areEqual('Looking', found.getSObjects('CaseComments')[0].get('CommentBody'), 'case comment body');
    }

    @IsTest
    static void accountChildRelationshipsStayUnchanged() {
        Account account = new Account(Name = 'Std Child Account');
        insert account;
        Contact contact = new Contact(LastName = 'AccountChild', AccountId = account.Id);
        insert contact;
        Opportunity opportunity = new Opportunity(Name = 'Account Deal', StageName = 'Prospecting', CloseDate = Date.today(), AccountId = account.Id);
        insert opportunity;

        Account found = [SELECT Id, (SELECT Id, LastName FROM Contacts), (SELECT Id FROM Opportunities) FROM Account WHERE Id = :account.Id];
        Assert.areEqual(1, found.getSObjects('Contacts').size(), 'account contacts');
        Assert.areEqual(contact.Id, found.getSObjects('Contacts')[0].Id, 'account contact id');
        Assert.areEqual(1, found.getSObjects('Opportunities').size(), 'account opportunities');
        Assert.areEqual(opportunity.Id, found.getSObjects('Opportunities')[0].Id, 'account opportunity id');

        assertRelationship('Account', 'Contacts', 'Contact', 'AccountId');
        assertRelationship('Account', 'Opportunities', 'Opportunity', 'AccountId');
        assertRelationship('Account', 'Cases', 'Case', 'AccountId');
        assertRelationship('Account', 'Tasks', 'Task', 'WhatId');
        assertRelationship('Account', 'Events', 'Event', 'WhatId');
        assertRelationship('Account', 'ChildAccounts', 'Account', 'ParentId');
        assertRelationship('Account', 'AccountContactRelations', 'AccountContactRelation', 'AccountId');
        assertRelationship('Account', 'AccountContactRoles', 'AccountContactRole', 'AccountId');
        assertRelationship('Account', 'Assets', 'Asset', 'AccountId');
        assertRelationship('Account', 'Orders', 'Order', 'AccountId');
        assertRelationship('Account', 'Contracts', 'Contract', 'AccountId');
        assertRelationship('Account', 'Notes', 'Note', 'ParentId');
        assertRelationship('Account', 'Attachments', 'Attachment', 'ParentId');
    }

    @IsTest
    static void accountOrderAndChildAccountSubqueriesReturnChildren() {
        Account parent = new Account(Name = 'Parent Account');
        insert parent;
        Account child = new Account(Name = 'Child Account', ParentId = parent.Id);
        insert child;
        Order salesOrder = new Order(
            Name = 'Parent Order',
            AccountId = parent.Id,
            Status = 'Draft',
            EffectiveDate = Date.today()
        );
        insert salesOrder;
        Contract contract = new Contract(AccountId = parent.Id, Status = 'Draft', StartDate = Date.today(), ContractTerm = 12);
        insert contract;

        Account found = [
            SELECT Id,
                (SELECT Id FROM ChildAccounts),
                (SELECT Id FROM Orders),
                (SELECT Id FROM Contracts)
            FROM Account
            WHERE Id = :parent.Id
        ];
        Assert.areEqual(1, found.getSObjects('ChildAccounts').size(), 'child accounts');
        Assert.areEqual(child.Id, found.getSObjects('ChildAccounts')[0].Id, 'child account id');
        Assert.areEqual(1, found.getSObjects('Orders').size(), 'account orders');
        Assert.areEqual(salesOrder.Id, found.getSObjects('Orders')[0].Id, 'account order id');
        Assert.areEqual(1, found.getSObjects('Contracts').size(), 'account contracts');
        Assert.areEqual(contract.Id, found.getSObjects('Contracts')[0].Id, 'account contract id');
    }

    static void assertRelationship(String parentName, String relationshipName, String childName, String fieldName) {
        Boolean described = false;
        Schema.SObjectType parentType = Account.SObjectType;
        if (parentName == 'Contact') {
            parentType = Contact.SObjectType;
        } else if (parentName == 'Opportunity') {
            parentType = Opportunity.SObjectType;
        } else if (parentName == 'Case') {
            parentType = Case.SObjectType;
        }
        for (Schema.ChildRelationship relationship : parentType.getDescribe().getChildRelationships()) {
            if (relationship.getRelationshipName() == relationshipName) {
                described = true;
                Assert.areEqual(childName, relationship.getChildSObject().getDescribe().getName(), parentName + ' ' + relationshipName + ' child');
                Assert.areEqual(fieldName, relationship.getField().getDescribe().getName(), parentName + ' ' + relationshipName + ' field');
            }
        }
        Assert.isTrue(described, parentName + ' describes ' + relationshipName);
    }
}
