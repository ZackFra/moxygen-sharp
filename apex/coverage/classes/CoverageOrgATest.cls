@IsTest
private class CoverageOrgATest {
    @IsTest
    static void fieldFlags() {
        Assert.isFalse(Account.CreatedDate.getDescribe().isNillable());
        Assert.isFalse(Account.CreatedDate.getDescribe().isCreateable());
        Assert.isTrue(Account.Phone.getDescribe().isNillable());
        Assert.isTrue(Account.Phone.getDescribe().isUpdateable());
        Assert.isFalse(Account.Description.getDescribe().isFilterable());
        Assert.isFalse(Account.AnnualRevenue.getDescribe().isGroupable());
        Assert.isTrue(Case.CaseNumber.getDescribe().isAutoNumber());
        Assert.isTrue(Task.WhatId.getDescribe().isNamePointing());
        Assert.isFalse(OpportunityLineItem.OpportunityId.getDescribe().isUpdateable());
    }

    @IsTest
    static void fieldProperties() {
        Assert.areEqual(0, Account.Name.getDescribe().getPrecision());
        Assert.areEqual(3, Opportunity.Probability.getDescribe().getPrecision());
        Assert.areEqual(2, OpportunityLineItem.Quantity.getDescribe().getScale());
        Assert.areEqual(false, Product2.IsActive.getDescribe().getDefaultValue());
        Assert.areEqual('Planned', Campaign.Status.getDescribe().getDefaultValue());
        Assert.isTrue(Account.Industry.getDescribe().getPicklistValues().size() >= 32);
        Assert.areEqual('Apparel', Account.Industry.getDescribe().getPicklistValues()[1].getValue());
        Assert.areEqual(4, Account.Ownership.getDescribe().getPicklistValues().size());
    }

    @IsTest
    static void objectFlags() {
        Assert.isTrue(Account.SObjectType.getDescribe().isMergeable());
        Assert.isFalse(Opportunity.SObjectType.getDescribe().isMergeable());
        Assert.isFalse(User.SObjectType.getDescribe().isDeletable());
        Assert.isFalse(CampaignMember.SObjectType.getDescribe().isSearchable());
        Assert.areEqual('Opportunities', Opportunity.SObjectType.getDescribe().getLabelPlural());
        Assert.areEqual('Product', Product2.SObjectType.getDescribe().getLabel());
    }

    @IsTest
    static void aggregatesAndChildren() {
        Account first = new Account(Name = 'OrgAone', AnnualRevenue = 40);
        insert new List<Account>{ first, new Account(Name = 'OrgAtwo', AnnualRevenue = 60) };
        AggregateResult r = [SELECT SUM(AnnualRevenue) s, AVG(AnnualRevenue) a, COUNT(Id) c FROM Account WHERE Name LIKE 'OrgA%'];
        Assert.areEqual('100.0', String.valueOf(r.get('s')));
        Assert.areEqual('50.0', String.valueOf(r.get('a')));
        Assert.areEqual('2', String.valueOf(r.get('c')));
        insert new Account(Name = 'OrgAthree', Industry = 'Banking');
        Assert.areEqual('Banking', [SELECT Industry i FROM Account WHERE Name LIKE 'OrgA%' GROUP BY Industry ORDER BY Industry DESC][0].get('i'));
        Account a = [SELECT Id, (SELECT Id FROM Contacts) FROM Account WHERE Id = :first.Id];
        Assert.isNull(a.getSObjects('Contacts'));
        Assert.areEqual(0, a.Contacts.size());
    }
}
