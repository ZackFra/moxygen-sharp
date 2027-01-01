@IsTest
private class CoverageCrmObjectsTest {
    @IsTest
    static void campaignMembersAndContactRoles() {
        Campaign campaign = new Campaign(Name = 'Spring');
        insert campaign;
        Lead lead = new Lead(LastName = 'Ng', Company = 'Desk');
        insert lead;
        Account account = new Account(Name = 'CrmDesk');
        insert account;
        Contact contact = new Contact(LastName = 'Chen', AccountId = account.Id);
        insert contact;

        CampaignMember member = new CampaignMember(CampaignId = campaign.Id, LeadId = lead.Id, Status = 'Sent');
        insert member;
        CampaignMember storedMember = [SELECT CampaignId, LeadId, ContactId, Status FROM CampaignMember WHERE Id = :member.Id];
        Assert.areEqual(campaign.Id, storedMember.CampaignId, 'campaign member campaign');
        Assert.areEqual(lead.Id, storedMember.LeadId, 'campaign member lead');
        Assert.areEqual('Sent', storedMember.Status, 'campaign member status');

        CampaignMember contactMember = new CampaignMember(CampaignId = campaign.Id, ContactId = contact.Id, Status = 'Responded');
        insert contactMember;
        CampaignMember storedContactMember = [SELECT ContactId FROM CampaignMember WHERE Id = :contactMember.Id];
        Assert.areEqual(contact.Id, storedContactMember.ContactId, 'campaign member contact');

        Opportunity opportunity = new Opportunity(Name = 'Crm Deal', StageName = 'Prospecting', CloseDate = Date.today(), AccountId = account.Id);
        insert opportunity;
        OpportunityContactRole role = new OpportunityContactRole(OpportunityId = opportunity.Id, ContactId = contact.Id, Role = 'Decision Maker', IsPrimary = true);
        insert role;
        OpportunityContactRole storedRole = [SELECT OpportunityId, ContactId, Role, IsPrimary FROM OpportunityContactRole WHERE Id = :role.Id];
        Assert.areEqual(opportunity.Id, storedRole.OpportunityId, 'contact role opportunity');
        Assert.areEqual(contact.Id, storedRole.ContactId, 'contact role contact');
        Assert.areEqual('Decision Maker', storedRole.Role, 'contact role');
        Assert.areEqual(true, storedRole.IsPrimary, 'primary role');
        Assert.areEqual('CampaignMember', CampaignMember.SObjectType.getDescribe().getName(), 'campaign member describe');
        Assert.areEqual('Status', CampaignMember.Status.getDescribe().getName(), 'campaign member status token');
    }

    @IsTest
    static void assetsContractsProfilesAndRoles() {
        Account account = new Account(Name = 'AssetDesk');
        insert account;
        Contact contact = new Contact(LastName = 'Patel', AccountId = account.Id);
        insert contact;
        Product2 product = new Product2(Name = 'Device', IsActive = true);
        insert product;

        Asset asset = new Asset(Name = 'Laptop', AccountId = account.Id, ContactId = contact.Id, Product2Id = product.Id, Status = 'Purchased', SerialNumber = 'SN-1');
        insert asset;
        Asset storedAsset = [SELECT Name, AccountId, ContactId, Product2Id, Status, SerialNumber FROM Asset WHERE Id = :asset.Id];
        Assert.areEqual('Laptop', storedAsset.Name, 'asset name');
        Assert.areEqual(account.Id, storedAsset.AccountId, 'asset account');
        Assert.areEqual(contact.Id, storedAsset.ContactId, 'asset contact');
        Assert.areEqual(product.Id, storedAsset.Product2Id, 'asset product');
        Assert.areEqual('Purchased', storedAsset.Status, 'asset status');
        Assert.areEqual('SN-1', storedAsset.SerialNumber, 'asset serial');

        Contract contract = new Contract(AccountId = account.Id, Status = 'Draft', StartDate = Date.today(), ContractTerm = 12);
        insert contract;
        Contract storedContract = [SELECT AccountId, Status, StartDate, ContractTerm FROM Contract WHERE Id = :contract.Id];
        Assert.areEqual(account.Id, storedContract.AccountId, 'contract account');
        Assert.areEqual('Draft', storedContract.Status, 'contract status');
        Assert.areEqual(Date.today(), storedContract.StartDate, 'contract start');
        Assert.areEqual(12, storedContract.ContractTerm, 'contract term');

        Profile profile = new Profile();
        profile.Name = 'Standard User';
        profile.DeveloperName = 'Standard';
        Assert.areEqual('Standard User', profile.Name, 'profile name');
        Assert.areEqual('Standard', profile.DeveloperName, 'profile developer name');
        Assert.areEqual('Name', Profile.Name.getDescribe().getName(), 'profile name token');

        UserRole role = new UserRole();
        role.Name = 'CEO';
        role.DeveloperName = 'CEO';
        Assert.areEqual('CEO', role.Name, 'role name');
        Assert.areEqual('CEO', role.DeveloperName, 'role developer name');
        Assert.areEqual('DeveloperName', UserRole.DeveloperName.getDescribe().getName(), 'role developer token');
        Assert.areEqual('DeveloperName', RecordType.DeveloperName.getDescribe().getName(), 'record type developer token');
    }

    @IsTest
    static void relatedCrmObjectsRoundTrip() {
        Account account = new Account(Name = 'RelatedDesk');
        insert account;
        Contact contact = new Contact(LastName = 'Ortiz', AccountId = account.Id);
        insert contact;
        Opportunity opportunity = new Opportunity(Name = 'Related Deal', StageName = 'Prospecting', CloseDate = Date.today(), AccountId = account.Id);
        insert opportunity;
        Case supportCase = new Case(Subject = 'Need help', Status = 'New', AccountId = account.Id);
        insert supportCase;
        Campaign campaign = new Campaign(Name = 'Related Campaign');
        insert campaign;

        insert new AccountContactRelation(AccountId = account.Id, ContactId = contact.Id, Roles = 'Decision Maker', IsDirect = true);
        insert new AccountContactRole(AccountId = account.Id, ContactId = contact.Id, Role = 'Decision Maker', IsPrimary = true);
        insert new CaseContactRole(CasesId = supportCase.Id, ContactId = contact.Id, Role = 'Technical Contact');
        insert new CampaignMemberStatus(CampaignId = campaign.Id, Label = 'Sent', IsDefault = true, HasResponded = false);
        insert new OpportunityCompetitor(OpportunityId = opportunity.Id, CompetitorName = 'Other Co');
        insert new Quote(Name = 'Related Quote', OpportunityId = opportunity.Id, Status = 'Draft');
        insert new EmailMessage(Subject = 'Hello', Status = '3', ParentId = supportCase.Id, FromAddress = 'a@example.com', ToAddress = 'b@example.com', TextBody = 'Body');
        insert new WorkOrder(Subject = 'Install', Status = 'New', AccountId = account.Id);
        insert new Entitlement(Name = 'Support', AccountId = account.Id, StartDate = Date.today());
        insert new Solution(SolutionName = 'Reset', Status = 'Draft');
        insert new Topic(Name = 'Coverage');

        Assert.areEqual(1, [SELECT Id FROM AccountContactRelation WHERE AccountId = :account.Id].size(), 'account contact relation');
        Assert.areEqual(1, [SELECT Id FROM AccountContactRole WHERE AccountId = :account.Id].size(), 'account contact role');
        Assert.areEqual(1, [SELECT Id FROM CaseContactRole WHERE CasesId = :supportCase.Id].size(), 'case contact role');
        Assert.areEqual(1, [SELECT Id FROM CampaignMemberStatus WHERE CampaignId = :campaign.Id].size(), 'campaign member status');
        Assert.areEqual(1, [SELECT Id FROM OpportunityCompetitor WHERE OpportunityId = :opportunity.Id].size(), 'competitor');
        Assert.areEqual(1, [SELECT Id FROM Quote WHERE OpportunityId = :opportunity.Id].size(), 'quote');
        Assert.areEqual(1, [SELECT Id FROM EmailMessage WHERE ParentId = :supportCase.Id].size(), 'email message');
        Assert.areEqual(1, [SELECT Id FROM WorkOrder WHERE AccountId = :account.Id].size(), 'work order');
        Assert.areEqual(1, [SELECT Id FROM Entitlement WHERE AccountId = :account.Id].size(), 'entitlement');
        Assert.areEqual(1, [SELECT Id FROM Solution WHERE SolutionName = 'Reset'].size(), 'solution');
        Assert.areEqual(1, [SELECT Id FROM Topic WHERE Name = 'Coverage'].size(), 'topic');
    }
}
