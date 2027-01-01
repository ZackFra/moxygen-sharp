@IsTest
private class CoverageApexSetupTest {
    @IsTest
    static void apexTriggerRowsMatchLocalTriggers() {
        List<ApexTrigger> triggers = [
            SELECT Id, Name, NamespacePrefix, TableEnumOrId, Status, IsValid, ApiVersion, Body
            FROM ApexTrigger
            WHERE Name = 'AccountCoverageTrigger'
        ];
        Assert.areEqual(1, triggers.size(), 'account trigger is queryable');
        Assert.areEqual('AccountCoverageTrigger', triggers[0].Name, 'trigger name');
        Assert.areEqual(null, triggers[0].NamespacePrefix, 'unpackaged namespace');
        Assert.areEqual('Account', triggers[0].TableEnumOrId, 'trigger object');
        Assert.areEqual('Active', triggers[0].Status, 'trigger status');
        Assert.areEqual(true, triggers[0].IsValid, 'trigger valid');
        Assert.isNotNull(triggers[0].ApiVersion, 'trigger api version');
        Assert.isTrue(String.isNotBlank(triggers[0].Body), 'trigger body');
        Assert.areEqual('ApexTrigger', ApexTrigger.SObjectType.getDescribe().getName(), 'trigger describe');
        Assert.areEqual('TableEnumOrId', ApexTrigger.TableEnumOrId.getDescribe().getName(), 'table token');

        List<ApexTrigger> eventTriggers = [
            SELECT Name, TableEnumOrId, Status
            FROM ApexTrigger
            WHERE Name = 'CoverageEventTrigger'
        ];
        Assert.areEqual(1, eventTriggers.size(), 'platform event trigger');
        Assert.areEqual('CoverageEvent__e', eventTriggers[0].TableEnumOrId, 'event object');
        Assert.areEqual('Active', eventTriggers[0].Status, 'event trigger status');
    }

    @IsTest
    static void apexPagesAreQueryable() {
        List<ApexPage> pages = [
            SELECT Id, Name, MasterLabel, ControllerType, ControllerKey, ApiVersion
            FROM ApexPage
        ];
        Assert.isNotNull(pages, 'apex page query');
        Assert.areEqual('ApexPage', ApexPage.SObjectType.getDescribe().getName(), 'page describe');
        Assert.areEqual('MasterLabel', ApexPage.MasterLabel.getDescribe().getName(), 'label token');
        Assert.areEqual('ControllerType', ApexPage.ControllerType.getDescribe().getName(), 'controller token');

        if (pages.isEmpty()) {
            ApexPage inserted = new ApexPage(
                Name = 'CoverageHome',
                MasterLabel = 'Coverage Home',
                ControllerType = 'Not Specified',
                ApiVersion = 61
            );
            Database.SaveResult saved = Database.insert(inserted, false);
            Assert.isTrue(saved.isSuccess(), 'setup page insert');
            pages = [
                SELECT Name, MasterLabel, ControllerType, ApiVersion
                FROM ApexPage
                WHERE Name = 'CoverageHome'
            ];
            Assert.areEqual(1, pages.size(), 'inserted page is queryable');
            Assert.areEqual('CoverageHome', pages[0].Name, 'inserted page name');
            Assert.areEqual('Coverage Home', pages[0].MasterLabel, 'inserted page label');
        } else {
            Assert.isTrue(String.isNotBlank(pages[0].Name), 'page name');
            Assert.isNotNull(pages[0].MasterLabel, 'page label');
        }
    }
}
