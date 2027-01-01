@IsTest
private class CoverageLeadConvertTest {
    @IsTest
    static void convertMarksLeadAndConvertedIds() {
        Lead lead = new Lead(LastName = 'Ng', FirstName = 'Ada', Company = 'Convert Co');
        insert lead;

        Database.LeadConvert convert = new Database.LeadConvert();
        convert.setLeadId(lead.Id);
        convert.setConvertedStatus('Closed - Converted');
        convert.setDoNotCreateOpportunity(false);
        Database.LeadConvertResult converted = Database.convertLead(convert);

        Assert.isTrue(converted.isSuccess(), 'lead converted');
        Id accountId = converted.getAccountId();
        Id contactId = converted.getContactId();
        Id opportunityId = converted.getOpportunityId();
        Assert.isNotNull(accountId, 'account created');
        Assert.isNotNull(contactId, 'contact created');
        Assert.isNotNull(opportunityId, 'opportunity created');

        Lead found = [SELECT Id, Status, IsConverted, ConvertedAccountId, ConvertedContactId, ConvertedOpportunityId, ConvertedDate FROM Lead WHERE Id = :lead.Id];
        Assert.areEqual(true, found.IsConverted, 'lead is converted');
        Assert.areEqual('Closed - Converted', found.Status, 'converted status');
        Assert.areEqual(accountId, found.ConvertedAccountId, 'converted account id');
        Assert.areEqual(contactId, found.ConvertedContactId, 'converted contact id');
        Assert.areEqual(opportunityId, found.ConvertedOpportunityId, 'converted opportunity id');
        Assert.isNotNull(found.ConvertedDate, 'converted date');
        Assert.areEqual(1, [SELECT Id FROM Account WHERE Id = :accountId].size(), 'account stored');
        Assert.areEqual(1, [SELECT Id FROM Contact WHERE Id = :contactId].size(), 'contact stored');
        Assert.areEqual(1, [SELECT Id FROM Opportunity WHERE Id = :opportunityId].size(), 'opportunity stored');
    }

    @IsTest
    static void convertWithoutOpportunityLeavesOpportunityIdEmpty() {
        Lead lead = new Lead(LastName = 'Ng', Company = 'Desk');
        insert lead;

        Database.LeadConvert convert = new Database.LeadConvert();
        convert.setLeadId(lead.Id);
        convert.setConvertedStatus('Closed - Converted');
        convert.setDoNotCreateOpportunity(true);
        Database.LeadConvertResult converted = Database.convertLead(convert);

        Id accountId = converted.getAccountId();
        Id contactId = converted.getContactId();
        Lead found = [SELECT IsConverted, ConvertedAccountId, ConvertedContactId, ConvertedOpportunityId, Status FROM Lead WHERE Id = :lead.Id];
        Assert.areEqual(true, found.IsConverted, 'lead is converted');
        Assert.areEqual('Closed - Converted', found.Status, 'converted status');
        Assert.areEqual(accountId, found.ConvertedAccountId, 'converted account id');
        Assert.areEqual(contactId, found.ConvertedContactId, 'converted contact id');
        Assert.areEqual(null, found.ConvertedOpportunityId, 'no opportunity id');
        Assert.areEqual(null, converted.getOpportunityId(), 'result has no opportunity');
    }
}
