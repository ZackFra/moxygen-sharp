#!/usr/bin/env python3
"""Generates additional standard objects and fields.

  scripts/gen-standard-schema.py extract <sf-doc-to-json> <salesforce-key-prefixes>
      Reads the MIT-licensed upstream sources and writes
      third_party/salesforce-schema/schema.json.
  scripts/gen-standard-schema.py
      Regenerates the C# sources from third_party/salesforce-schema/schema.json.
"""
import glob, json, os, re, subprocess, sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
DATA = os.path.join(ROOT, 'third_party', 'salesforce-schema')
RT = os.path.join(ROOT, 'src', 'MoxygenSharp.Runtime')

NEW = """ContactPointAddress ContactPointEmail ContactPointPhone ContactPointConsent ContactPointTypeConsent
Individual PartyConsent DataUsePurpose DataUseLegalBasis EngagementChannelType AuthorizationForm
AuthorizationFormConsent ContactRequest AccountBrand AuthSession LoginHistory FlowDefinitionView FlowVersionView
ApexEmailNotification PermissionSetGroup PermissionSetGroupComponent
ContentDistribution ContentWorkspace ContentWorkspaceMember CurrencyType DatedConversionRate AppMenuItem
PlatformCachePartition PlatformCachePartitionType EmailMessageRelation ListEmail QueueSobject
OrgWideEmailAddress UserPreference EntitySubscription SetupAuditTrail ApexLog ApexTestQueueItem
ApexTestResult ApexTestRunResult DuplicateRecordSet DuplicateRecordItem CollaborationGroup
CollaborationGroupMember OpportunityStage LeadStatus CaseStatus TaskStatus TaskPriority ContractStatus
OrderStatus OpportunitySplit OpportunitySplitType OpportunityLineItemSchedule CallCenter Macro
CaseTeamRole CaseMilestone EntityMilestone SlaProcess LiveChatTranscript MessagingSession MessagingEndUser
ServiceAppointment AccountShare ContactShare LeadShare OpportunityShare CaseShare CampaignShare UserShare
AssetShare OrderShare""".split()

# Objects whose upstream data is missing or mixed with metadata-API shapes.
MANUAL = {
    'BatchApexErrorEvent': ('1QQ', 'ReplayId:STRING EventUuid:STRING AsyncApexJobId:REFERENCE>AsyncApexJob DoesExceedJobScopeMaxLength:BOOLEAN ExceptionType:STRING JobScope:TEXTAREA Message:TEXTAREA Phase:PICKLIST RequestId:STRING StackTrace:TEXTAREA'),
    'UserRecordAccess': ('', 'UserId:REFERENCE>User RecordId:STRING HasReadAccess:BOOLEAN HasEditAccess:BOOLEAN HasDeleteAccess:BOOLEAN HasTransferAccess:BOOLEAN HasAllAccess:BOOLEAN MaxAccessLevel:PICKLIST'),
    'EntityDefinition': ('4ie', 'DurableId:STRING QualifiedApiName:STRING NamespacePrefix:STRING DeveloperName:STRING MasterLabel:STRING Label:STRING PluralLabel:STRING DefaultCompactLayoutId:STRING IsCustomizable:BOOLEAN IsApexTriggerable:BOOLEAN IsWorkflowEnabled:BOOLEAN IsProcessEnabled:BOOLEAN IsCompactLayoutable:BOOLEAN KeyPrefix:STRING IsCustomSetting:BOOLEAN IsDeprecatedAndHidden:BOOLEAN IsReplicateable:BOOLEAN IsRetrieveable:BOOLEAN IsSearchLayoutable:BOOLEAN IsSearchable:BOOLEAN IsTriggerable:BOOLEAN IsIdEnabled:BOOLEAN IsEverCreatable:BOOLEAN IsEverUpdatable:BOOLEAN IsEverDeletable:BOOLEAN IsFeedEnabled:BOOLEAN IsQueryable:BOOLEAN IsMruEnabled:BOOLEAN IsLayoutable:BOOLEAN PublisherId:STRING IsFlsEnabled:BOOLEAN HasSubtypes:BOOLEAN IsSubtype:BOOLEAN IsAutoActivityCaptureEnabled:BOOLEAN IsInterface:BOOLEAN ImplementsInterfaces:STRING ImplementedBy:STRING ExtendsInterfaces:STRING ExtendedBy:STRING DefaultImplementation:STRING InternalSharingModel:PICKLIST ExternalSharingModel:PICKLIST'),
    'FieldDefinition': ('4fe', 'DurableId:STRING QualifiedApiName:STRING EntityDefinitionId:REFERENCE>EntityDefinition NamespacePrefix:STRING DeveloperName:STRING MasterLabel:STRING Label:STRING Length:INTEGER DataType:STRING ServiceDataTypeId:STRING ValueTypeId:STRING ExtraTypeInfo:STRING IsCalculated:BOOLEAN IsHighScaleNumber:BOOLEAN IsHtmlFormatted:BOOLEAN IsNameField:BOOLEAN IsNillable:BOOLEAN IsWorkflowFilterable:BOOLEAN IsCompactLayoutable:BOOLEAN Precision:INTEGER Scale:INTEGER IsFieldHistoryTracked:BOOLEAN IsIndexed:BOOLEAN IsApiFilterable:BOOLEAN IsApiSortable:BOOLEAN IsListFilterable:BOOLEAN IsListSortable:BOOLEAN IsApiGroupable:BOOLEAN IsListVisible:BOOLEAN ControllingFieldDefinitionId:REFERENCE>FieldDefinition LastModifiedDate:DATETIME LastModifiedById:REFERENCE>User PublisherId:STRING RelationshipName:STRING ReferenceTargetField:STRING IsCompound:BOOLEAN IsSearchPrefilterable:BOOLEAN IsPolymorphicForeignKey:BOOLEAN BusinessOwnerId:REFERENCE>Group,User BusinessStatus:PICKLIST SecurityClassification:PICKLIST ComplianceGroup:MULTIPICKLIST Description:TEXTAREA'),
}
HISTORY = {'AccountHistory': 'Account', 'ContactHistory': 'Contact', 'LeadHistory': 'Lead', 'CaseHistory': 'Case',
           'ContractHistory': 'Contract', 'OpportunityFieldHistory': 'Opportunity', 'IndividualHistory': 'Individual',
           'ContactPointAddressHistory': 'ContactPointAddress', 'ContactPointEmailHistory': 'ContactPointEmail',
           'ContactPointPhoneHistory': 'ContactPointPhone'}
for h, p in HISTORY.items():
    MANUAL[h] = ('017', f'{p}Id:REFERENCE>{p} Field:PICKLIST DataType:PICKLIST OldValue:ANYTYPE NewValue:ANYTYPE')
# Objects added at generation time, so they survive without re-extracting schema.json.
SUPPLEMENT = {
    'Report': ('00O', True, 'Name:STRING DeveloperName:STRING NamespacePrefix:STRING Description:STRING FolderName:STRING Format:PICKLIST ReportTypeApiName:STRING LastRunDate:DATETIME LastViewedDate:DATETIME LastReferencedDate:DATETIME'),
    'ListView': ('00B', False, 'Name:STRING DeveloperName:STRING NamespacePrefix:STRING SobjectType:PICKLIST IsSoqlCompatible:BOOLEAN LastViewedDate:DATETIME LastReferencedDate:DATETIME'),
    'AiJobRun': ('9Px', True, 'Name:STRING Label:STRING JobType:PICKLIST Target:STRING Status:PICKLIST StartTime:DATETIME EndTime:DATETIME ErrorMessage:TEXTAREA Input:TEXTAREA TotalInputSize:INTEGER'),
    'AiJobRunItem': ('9Py', False, 'Name:STRING AiJobRunId:REFERENCE>AiJobRun Status:PICKLIST Input:TEXTAREA PreprocessedInput:TEXTAREA Response:TEXTAREA ErrorMessage:TEXTAREA ErrorCode:STRING'),
    'ApexTypeImplementor': ('0Ty', False, 'DurableId:STRING ApexClassId:REFERENCE>ApexClass ClassName:STRING ClassNamespacePrefix:STRING InterfaceApexClassId:REFERENCE>ApexClass InterfaceName:STRING InterfaceNamespacePrefix:STRING IsConcrete:BOOLEAN'),
    'Location': ('131', True, 'Name:STRING LocationType:PICKLIST Description:TEXTAREA ExternalReference:STRING IsInventoryLocation:BOOLEAN IsMobile:BOOLEAN ConstructionStartDate:DATE ConstructionEndDate:DATE OpenDate:DATE CloseDate:DATE PossessionDate:DATE RemodelStartDate:DATE RemodelEndDate:DATE TimeZone:PICKLIST Latitude:DOUBLE Longitude:DOUBLE LocationLevel:INTEGER ParentLocationId:REFERENCE>Location RootLocationId:REFERENCE>Location VisitorAddressId:REFERENCE>Address'),
    'Address': ('130', False, 'Name:STRING ParentId:REFERENCE>Location LocationType:PICKLIST AddressType:PICKLIST Street:TEXTAREA City:STRING State:STRING PostalCode:STRING Country:STRING StateCode:PICKLIST CountryCode:PICKLIST Latitude:DOUBLE Longitude:DOUBLE GeocodeAccuracy:PICKLIST Description:TEXTAREA DrivingDirections:TEXTAREA TimeZone:PICKLIST'),
    'NamedCredential': ('0XA', False, 'DeveloperName:STRING MasterLabel:STRING NamespacePrefix:STRING Language:PICKLIST Endpoint:URL PrincipalType:PICKLIST CalloutOptionsGenerateAuthorizationHeader:BOOLEAN CalloutOptionsAllowMergeFieldsInHeader:BOOLEAN CalloutOptionsAllowMergeFieldsInBody:BOOLEAN'),
    'FiscalYearSettings': ('022', False, 'Name:STRING Description:STRING StartDate:DATE EndDate:DATE IsStandardYear:BOOLEAN PeriodId:REFERENCE>Period PeriodLabelScheme:PICKLIST PeriodPrefix:PICKLIST QuarterLabelScheme:PICKLIST QuarterPrefix:PICKLIST WeekLabelScheme:PICKLIST WeekStartDay:INTEGER YearType:PICKLIST'),
    'Period': ('026', False, 'FiscalYearSettingsId:REFERENCE>FiscalYearSettings Type:PICKLIST StartDate:DATE EndDate:DATE IsForecastPeriod:BOOLEAN QuarterLabel:PICKLIST PeriodLabel:PICKLIST Number:INTEGER FullyQualifiedLabel:STRING'),
    'UserPermissionAccess': ('0up', False, 'LastCacheUpdate:DATETIME PermissionsViewSetup:BOOLEAN PermissionsViewAllData:BOOLEAN PermissionsModifyAllData:BOOLEAN PermissionsApiEnabled:BOOLEAN PermissionsAuthorApex:BOOLEAN PermissionsCustomizeApplication:BOOLEAN PermissionsManageUsers:BOOLEAN PermissionsEditTask:BOOLEAN PermissionsEditEvent:BOOLEAN PermissionsEditOppLineUnitPrice:BOOLEAN PermissionsTransferAnyEntity:BOOLEAN PermissionsTransferAnyCase:BOOLEAN PermissionsTransferAnyLead:BOOLEAN PermissionsConvertLeads:BOOLEAN PermissionsImportLeads:BOOLEAN PermissionsExportReport:BOOLEAN PermissionsRunReports:BOOLEAN PermissionsManageReportsInPubFolders:BOOLEAN PermissionsEditPublicReports:BOOLEAN PermissionsEditPublicFilters:BOOLEAN PermissionsEditPublicTemplates:BOOLEAN PermissionsCreateCustomizeReports:BOOLEAN PermissionsCreateCustomizeDashboards:BOOLEAN PermissionsCreateCustomizeFilters:BOOLEAN PermissionsViewAllUsers:BOOLEAN PermissionsViewRoles:BOOLEAN PermissionsViewAllCustomSettings:BOOLEAN PermissionsViewEventLogFiles:BOOLEAN PermissionsViewHelpLink:BOOLEAN PermissionsViewGlobalHeader:BOOLEAN PermissionsViewDeveloperName:BOOLEAN PermissionsManageAuthProviders:BOOLEAN PermissionsManageCustomPermissions:BOOLEAN PermissionsManageDashbdsInPubFolders:BOOLEAN PermissionsManageDataCategories:BOOLEAN PermissionsManageInternalUsers:BOOLEAN PermissionsManageIpAddresses:BOOLEAN PermissionsManageLoginAccessPolicies:BOOLEAN PermissionsManagePasswordPolicies:BOOLEAN PermissionsManageProfilesPermissionsets:BOOLEAN PermissionsManageRoles:BOOLEAN PermissionsManageSharing:BOOLEAN PermissionsManageSandboxes:BOOLEAN PermissionsManageTranslation:BOOLEAN PermissionsManageContentPermissions:BOOLEAN PermissionsManageContentTypes:BOOLEAN PermissionsManageBusinessHourHolidays:BOOLEAN PermissionsManageCallCenters:BOOLEAN PermissionsManageCases:BOOLEAN PermissionsManageCategories:BOOLEAN PermissionsManageCertificates:BOOLEAN PermissionsManageCssUsers:BOOLEAN PermissionsManageCustomReportTypes:BOOLEAN PermissionsManageDataIntegrations:BOOLEAN PermissionsManageDynamicDashboards:BOOLEAN PermissionsManageEmailClientConfig:BOOLEAN PermissionsManageEntitlements:BOOLEAN PermissionsManageInteraction:BOOLEAN PermissionsManageLeads:BOOLEAN PermissionsManageMobile:BOOLEAN PermissionsManageNetworks:BOOLEAN PermissionsManagePackageLicenses:BOOLEAN PermissionsManagePartners:BOOLEAN PermissionsManageQuotas:BOOLEAN PermissionsManageRemoteAccess:BOOLEAN PermissionsManageSolutions:BOOLEAN PermissionsManageSynonyms:BOOLEAN PermissionsModifyMetadata:BOOLEAN PermissionsAssignPermissionSets:BOOLEAN PermissionsResetPasswords:BOOLEAN PermissionsPasswordNeverExpires:BOOLEAN PermissionsBulkApiHardDelete:BOOLEAN PermissionsCanInsertFeedSystemFields:BOOLEAN PermissionsChatterInternalUser:BOOLEAN PermissionsCreateWorkspaces:BOOLEAN PermissionsEmailMass:BOOLEAN PermissionsEmailSingle:BOOLEAN PermissionsInstallPackaging:BOOLEAN PermissionsLightningExperienceUser:BOOLEAN PermissionsUseTeamReassignWizards:BOOLEAN PermissionsViewPublicDashboards:BOOLEAN PermissionsViewPublicReports:BOOLEAN PermissionsActivateContract:BOOLEAN PermissionsActivitiesAccess:BOOLEAN PermissionsCanApproveFeedPost:BOOLEAN PermissionsEditActivatedOrders:BOOLEAN PermissionsEditBrandTemplates:BOOLEAN PermissionsEditCaseComments:BOOLEAN PermissionsEditHtmlTemplates:BOOLEAN PermissionsEditMyDashboards:BOOLEAN PermissionsEditMyReports:BOOLEAN PermissionsEditReadonlyFields:BOOLEAN PermissionsEnableNotifications:BOOLEAN PermissionsFreezeUsers:BOOLEAN PermissionsIsSsoEnabled:BOOLEAN PermissionsNewReportBuilder:BOOLEAN PermissionsScheduleReports:BOOLEAN PermissionsSendAnnouncementEmails:BOOLEAN PermissionsSendSitRequests:BOOLEAN PermissionsShareInternalArticles:BOOLEAN PermissionsViewAllForecasts:BOOLEAN PermissionsViewContent:BOOLEAN PermissionsViewCustomerSentiment:BOOLEAN PermissionsViewDataCategories:BOOLEAN PermissionsViewMyTeamsDashboards:BOOLEAN PermissionsViewPlatformEvents:BOOLEAN'),
    'WorkOrderLineItem': ('1WL', False, 'LineItemNumber:STRING WorkOrderId:REFERENCE>WorkOrder ParentWorkOrderLineItemId:REFERENCE>WorkOrderLineItem RootWorkOrderLineItemId:REFERENCE>WorkOrderLineItem Description:TEXTAREA StartDate:DATETIME EndDate:DATETIME Subject:STRING Status:PICKLIST StatusCategory:PICKLIST Priority:PICKLIST IsClosed:BOOLEAN AssetId:REFERENCE>Asset OrderId:REFERENCE>Order PricebookEntryId:REFERENCE>PricebookEntry Product2Id:REFERENCE>Product2 Quantity:DOUBLE UnitPrice:CURRENCY Discount:PERCENT ListPrice:CURRENCY Subtotal:CURRENCY TotalPrice:CURRENCY Duration:DOUBLE DurationType:PICKLIST DurationInMinutes:DOUBLE MinimumCrewSize:INTEGER RecommendedCrewSize:INTEGER Street:TEXTAREA City:STRING State:STRING PostalCode:STRING Country:STRING Latitude:DOUBLE Longitude:DOUBLE GeocodeAccuracy:PICKLIST LastViewedDate:DATETIME LastReferencedDate:DATETIME'),
    'AuthProvider': ('0SO', False, 'ProviderType:PICKLIST FriendlyName:STRING DeveloperName:STRING RegistrationHandlerId:REFERENCE>ApexClass ExecutionUserId:REFERENCE>User ConsumerKey:STRING ConsumerSecret:STRING ErrorUrl:STRING AuthorizeUrl:STRING TokenUrl:STRING UserInfoUrl:STRING DefaultScopes:STRING IdTokenIssuer:STRING PluginId:REFERENCE>ApexClass CustomMetadataTypeRecord:STRING LogoutUrl:STRING SsoKickoffUrl:STRING LinkKickoffUrl:STRING OauthKickoffUrl:STRING'),
    'ThirdPartyAccountLink': ('0Jr', False, 'ThirdPartyAccountLinkKey:STRING UserId:REFERENCE>User SsoProviderId:REFERENCE>AuthProvider Handle:STRING RemoteIdentifier:STRING Provider:STRING SsoProviderName:STRING IsNotSsoUsable:BOOLEAN'),
    'SamlSsoConfig': ('0LE', False, 'DeveloperName:STRING MasterLabel:STRING NamespacePrefix:STRING Language:PICKLIST Version:PICKLIST Issuer:STRING AttributeName:STRING AttributeNameIdFormat:STRING Audience:STRING IdentityMapping:PICKLIST IdentityLocation:PICKLIST SamlJitHandlerId:REFERENCE>ApexClass ExecutionUserId:REFERENCE>User LoginUrl:STRING LogoutUrl:STRING ErrorUrl:STRING ValidationCert:STRING RequestSignatureMethod:PICKLIST SingleLogoutUrl:STRING SingleLogoutBinding:PICKLIST'),
    'NavigationLinkSet': ('0Lm', False, 'DeveloperName:STRING MasterLabel:STRING NamespacePrefix:STRING NetworkId:ID'),
    'NavigationMenuItem': ('0mi', False, 'Label:STRING Target:STRING Type:PICKLIST DefaultListViewId:REFERENCE>ListView AccessRestriction:PICKLIST ParentId:REFERENCE>NavigationMenuItem Position:INTEGER Status:PICKLIST TargetPrefs:PICKLIST NavigationLinkSetId:REFERENCE>NavigationLinkSet'),
}
# Fields added at generation time to objects that already exist.
SUPPLEMENT_FIELDS = {
    'Account': 'IsPersonAccount:BOOLEAN PersonContactId:REFERENCE>Contact PersonEmail:EMAIL PersonTitle:STRING PersonDepartment:STRING PersonBirthdate:DATE PersonMobilePhone:PHONE PersonHomePhone:PHONE PersonOtherPhone:PHONE PersonAssistantName:STRING PersonAssistantPhone:PHONE PersonLeadSource:PICKLIST PersonHasOptedOutOfEmail:BOOLEAN PersonHasOptedOutOfFax:BOOLEAN PersonDoNotCall:BOOLEAN PersonMailingStreet:TEXTAREA PersonMailingCity:STRING PersonMailingState:STRING PersonMailingPostalCode:STRING PersonMailingCountry:STRING PersonOtherStreet:TEXTAREA PersonOtherCity:STRING PersonOtherState:STRING PersonOtherPostalCode:STRING PersonOtherCountry:STRING',
    'Contact': 'IsPersonAccount:BOOLEAN',
    'RecordType': 'IsPersonType:BOOLEAN',
    'WorkOrder': 'WorkOrderNumber:STRING Description:TEXTAREA Priority:PICKLIST StatusCategory:PICKLIST IsClosed:BOOLEAN ContactId:REFERENCE>Contact CaseId:REFERENCE>Case AssetId:REFERENCE>Asset ParentWorkOrderId:REFERENCE>WorkOrder RootWorkOrderId:REFERENCE>WorkOrder Pricebook2Id:REFERENCE>Pricebook2 StartDate:DATETIME EndDate:DATETIME Duration:DOUBLE DurationType:PICKLIST DurationInMinutes:DOUBLE LineItemCount:INTEGER Subtotal:CURRENCY TotalPrice:CURRENCY GrandTotal:CURRENCY Discount:PERCENT Tax:CURRENCY Street:TEXTAREA City:STRING State:STRING PostalCode:STRING Country:STRING',
}
# These sObjects share a name with a System type, so their C# classes are renamed.
CLR = {'Location': 'LocationSObject', 'Address': 'AddressSObject'}
clr_name = lambda o: CLR.get(o, o)
SUPPLEMENT_CHILDREN = [['AiJobRun', 'AiJobRunItems', 'AiJobRunItem', 'AiJobRunId'],
                       ['FiscalYearSettings', 'Periods', 'Period', 'FiscalYearSettingsId'],
                       ['WorkOrder', 'WorkOrderLineItems', 'WorkOrderLineItem', 'WorkOrderId'],
                       ['WorkOrder', 'ChildWorkOrders', 'WorkOrder', 'ParentWorkOrderId']]
PICKLISTS = {'Account.Rating': ['Hot', 'Warm', 'Cold'], 'Lead.Rating': ['Hot', 'Warm', 'Cold']}
CHANGE_EVENTS = 'Account Contact Opportunity Lead Case Campaign ContactPointAddress ContactPointEmail ContactPointPhone Individual'.split()

# ObjectPermissions and FieldPermissions are owned by SecuritySchema.cs.
SKIP_EXISTING = {'ObjectPermissions', 'FieldPermissions', 'AggregateResult', 'Name', 'BusinessHours', 'Holiday', 'Partner', 'SetupEntityAccess', 'CustomPermission'}
COMMON = ['Id', 'OwnerId', 'RecordTypeId', 'CreatedDate', 'CreatedById', 'LastModifiedDate', 'LastModifiedById', 'SystemModstamp', 'IsDeleted']
AUDIT = ['Id', 'IsDeleted', 'CreatedDate', 'CreatedById', 'LastModifiedDate', 'LastModifiedById', 'SystemModstamp']
BASE_STRINGS = {'Name', 'FirstName', 'LastName', 'Type', 'Subject', 'Status', 'Email', 'Phone', 'Channel', 'Description'}
BASE_MEMBERS = BASE_STRINGS | set(COMMON) | {'Owner', 'RecordType', 'CreatedBy', 'LastModifiedBy', 'ApiName', 'id', 'ID'}

DENY = re.compile(r'^(MayEdit|IsLocked|CurrencyIsoCode|DefaultCurrencyIsoCode|Connection\w*Id|ActivityMetric\w*|ActionCadence\w*|'
                  r'ActiveTrackerCount|FirstCallDateTime|FirstEmailDateTime|ScheduledResumeDateTime|IsPriorityRecord|ExportStatus|'
                  r'FullName|ManageableState|Metadata|SymbolTable|UserPreferences\w+|EmailPreferences\w+|UserPermissions\w+|'
                  r'Permissions\w+|SelfServic\w+|WebTo\w+|Commerce\w+|Person\w+|IsPerson\w*|IsBuyer|ChannelProgram\w*|'
                  r'IsExcludedFrom\w+|IsSplit|IqScore|BuyerAttributes|ContactSource|DepartmentGroup|TitleType|'
                  r'Last\w*ChangedHistoryId|PricebookId|ProductId|TotalAmountAll\w+|TotalNumberof\w+|\w*Unique\w*MarketingLinkClicks|'
                  r'\w*Total(Emails|Form|Landing)\w+|\w*UniqueEmail\w+|CampaignStage|AggregationStrategy|HasContractCotermination|'
                  r'IsPricingContract|PricingSource|RenewalTerm\w*|UnitPriceUplift|Creator\w+|ConfigureDuringSale|IsSoldOnlyWithOtherProds|'
                  r'RecalculateTotalPrice|StockCheckMethod|TransferRecordMode|IsAssetizable|ProductClass|IsSerialized|'
                  r'OrderManagementReferenceIdentifier|ExternalCustomerReference|TotalAdj\w+|Total\w*AdjDist\w+|TaxLocaleType|'
                  r'RelatedOrderType|GrandTotalAmount|TotalTaxAmount|OrderedDate|BillingEmailAddress|BillingPhoneNumber|'
                  r'CalculationStatus|TimeSheetTemplateAssignments|DefaultDivision|CurrentStatus|WorkspaceId|WirelessEmail|'
                  r'JigsawImportLimitOverride|ContentSizeLong|VersionDataURL|LastTransferDate|AreMetricsLoggedToDataCloud|'
                  r'TotalTrusted\w+|NumKnowledgeService|DefaultTerritory\w+|DefaultAccountAndContactAccess|Max\w*Per\w+|'
                  r'UsesWebTo\w+|AllowsSelfServiceLogin|HomepageHtml|DailyWebTo\w+|LastWebTo\w+|DelegatedAuthenticationServiceUrl|'
                  r'IsEmailArchiveRequired|IsSyntheticCcEnabled|Field[1-5]|UserLicenseId|EntityDefinitionId|ParentCampaign)$')
DENY_ON = {'Account': {'MiddleName', 'Suffix', 'Salutation'}, 'Product2': {'Type'}, 'Profile': {'Type'}, 'UserRole': {'IsPartner'}}
ALLOW = {
    'OrderItem': 'AvailableQuantity Description EndDate ListPrice OrderItemNumber OriginalOrderItemId QuoteLineItemId ServiceDate TotalPrice',
    'Asset': 'AssetLevel AssetProvidedById AssetServicedById City Country Description DigitalAssetStatus ExternalIdentifier GeocodeAccuracy InstallDate IsCompetitorProduct IsInternal LastReferencedDate LastViewedDate Latitude Longitude ManufactureDate ParentId PostalCode Price ProductCode ProductDescription ProductFamily PurchaseDate Quantity RootAssetId State StatusReason StockKeepingUnit Street UsageEndDate Uuid',
}
INTEGERS = set('''PreferenceRank ChildrenCount ConvictionsCount ConsumerCreditScore InfluencerRating NumSecondsValid TriggerOrder
VersionNumber DecimalPlaces SortOrder ViewCount UserSortOrder DurationMilliseconds LogLength NumberOfEmployees
DurationInMinutes CallDurationInSeconds RecurrenceDayOfMonth RecurrenceDayOfWeekMask RecurrenceInterval WhatCount WhoCount
AgeInDays FiscalQuarter FiscalYear LastActivityInDays LastStageChangeInDays PushCount NumberOfQuantityInstallments
NumberOfRevenueInstallments ContentSize BodyLength CommentCount LikeCount Revision LineItemCount AssetLevel
MonthlyPageViewsEntitlement MonthlyPageViewsUsed ContractTerm FiscalYearStartMonth'''.split())
TYPES = {k: 'INTEGER' for k in INTEGERS}
TYPES.update({k: 'DATETIME' for k in ['LastReferencedDate', 'LastViewedDate', 'LastStageChangeDate']})
TYPES.update({k: 'TEXTAREA' for k in ['Description', 'HtmlBody', 'TextBody', 'Headers', 'SpecialTerms', 'Comments', 'AboutMe', 'Body', 'RequestDescription', 'StackTrace']})
TYPES.update({'TotalOpportunityQuantity': 'DOUBLE', 'ContentData': 'BASE64', 'Email': 'EMAIL', 'ValidatedFromAddress': 'PICKLIST',
              'FlowDefinitionView.ApiVersion': 'INTEGER', 'AppMenuItem.ApplicationId': 'ID',
              'CampaignMember.Type': 'STRING', 'EmailMessage.Status': 'PICKLIST'})
LISTS = {'ToIds', 'CcIds', 'BccIds', 'AttachmentIds', 'ContentDocumentIds', 'TaskWhoIds', 'EventWhoIds',
         'AcceptedEventInviteeIds', 'DeclinedEventInviteeIds', 'UndecidedEventInviteeIds'}
REFS = {'PartyId': 'Individual', 'UserOrGroupId': 'Group,User', 'LoginHistory.UserId': 'User', 'EmailMessage.FromId': 'Contact,Lead,User',
        'ContentVersion.FirstPublishLocationId': 'Account,Contact,Opportunity,Lead,Case,User', 'Event.RecurrenceActivityId': 'Event',
        'Quote.BillToContactId': 'Contact', 'Quote.QuoteAccountId': 'Account', 'CampaignMember.AccountId': 'Account',
        'ListEmail.RelatedToId': 'Account,Contact,Opportunity,Lead,Case'}
EXTRA = {'ContentVersion': ['FirstPublishLocationId'], 'Pricebook2': ['Description:TEXTAREA', 'IsArchived:BOOLEAN', 'LastViewedDate:DATETIME', 'LastReferencedDate:DATETIME'],
         'PricebookEntry': ['Name:STRING', 'ProductCode:STRING', 'IsArchived:BOOLEAN'], 'User': ['UserType:PICKLIST']}
ALIASES = {'Contact.Birthdate': ['BirthDate'], 'Event.ActivityDateTime': ['ActivityDatetime'], 'Task.TaskSubtype': ['TaskSubType'],
           'Account.Tradestyle': ['TradeStyle'], 'EmailMessage.ToIds': ['toIds'], 'Organization.IsSandbox': ['isSandbox'],
           'Organization.IsReadOnly': ['isReadOnly'], 'Organization.InstanceName': ['instanceName'],
           'Organization.NamespacePrefix': ['namespacePrefix'], 'PermissionSetGroup.Status': ['status'],
           'QueueSobject.SobjectType': ['SObjectType'], 'Account.PersonEmail': ['personEmail']
}


def existing_schema():
    src = open(os.path.join(RT, 'Schema', 'SchemaCatalog.cs')).read()
    approval = open(os.path.join(RT, 'Schema', 'ApprovalSchema.cs')).read()
    objs = dict(re.findall(r'RegisterStandard\("(\w+)", "(\w+)"', src))
    appr = dict(re.findall(r'RegisterApprovalObject\("(\w+)", "(\w+)"', approval))
    fields = {o: {} for o in list(objs) + list(appr)}
    for o, fn in re.findall(r'RegisterStandard\("(\w+)", "\w+", (\w+)\(', src):
        body = re.search(r'FieldDef\[\] ' + fn + r'\(.*?(?=\n    private|\n})', src, re.S).group(0)
        for f in (COMMON[:1] + COMMON[3:8] if 'SetupFields(' in body else COMMON):
            fields[o][f] = ['STRING', None]
        for f, t, r in re.findall(r'Field\((?:"\w+"|objectName), "(\w+)", DisplayType\.(\w+)(?:, "\w+", "([\w,]+)")?', body):
            fields[o][f] = [t, r or None]
    security = open(os.path.join(RT, 'Schema', 'SecuritySchema.cs')).read()
    for o, p in re.findall(r'RegisterStandard\("(\w+)", "(\w+)"', security):
        objs[o] = p
        fields[o] = {}
    for o, f, t, r in re.findall(r'Field\("(\w+)", "(\w+)", DisplayType\.(\w+)(?:, "\w+", "([\w,]+)")?', security):
        fields[o][f] = [t, r or None]
    return objs, appr, fields


def extract(doc_repo, prefix_repo):
    objs = {}
    for f in glob.glob(os.path.join(doc_repo, 'packages/salesforce-object-reference/src/doc/objects/*/*.json')):
        objs.update(json.load(open(f)))
    inv = {}
    for k, v in json.load(open(os.path.join(prefix_repo, 'key-prefixes.json'))).items():
        inv.setdefault(v, k)
    existing, appr, have = existing_schema()
    known = set(existing) | set(appr) | set(NEW) | set(MANUAL)
    known -= {'AggregateResult', 'Name'}

    def refs(o, f, p):
        r = REFS.get(f'{o}.{f}') or REFS.get(f)
        if r:
            return r
        cands = [p['x-object']] if p.get('x-object') else list(p.get('x-objects') or [])
        if not cands:
            guess = f[:-2]
            cands = [guess] if guess in known else []
        cands = [c for c in cands if c in known]
        return ','.join(cands[:12]) or None

    def convert(o, f, p):
        t = (p.get('type') or '').lower()
        fmt = p.get('format')
        if fmt in ('reference', 'salesforce-id') or t in ('reference', 'id'):
            return 'REFERENCE'
        m = {'date-time': 'DATETIME', 'date': 'DATE', 'time': 'TIME', 'currency': 'CURRENCY', 'percent': 'PERCENT',
             'uri': 'URL', 'phone': 'PHONE', 'email': 'EMAIL', 'byte': 'BASE64', 'enum': 'PICKLIST'}
        if fmt in m:
            return m[fmt]
        m2 = {'boolean': 'BOOLEAN', 'number': 'INTEGER', 'double': 'DOUBLE', 'integer': 'INTEGER', 'int': 'INTEGER',
              'currency': 'CURRENCY', 'picklist': 'PICKLIST', 'datetime': 'DATETIME', 'date': 'DATE', 'url': 'URL', 'textarea': 'TEXTAREA'}
        if t in m2:
            return m2[t]
        if t == 'object':
            return None
        if 'enum' in p:
            return 'PICKLIST'
        if re.match(r'^(Is|Has|Can)[A-Z]', f):
            return 'BOOLEAN'
        return 'STRING'

    def parse(spec):
        out = {}
        for item in spec:
            f, _, t = item.partition(':')
            t, _, r = t.partition('>')
            out[f] = [t or 'REFERENCE', r or None]
        return out

    result = {}
    for o in [x for x in existing if x not in SKIP_EXISTING] + NEW:
        props = objs.get(o, {}).get('properties', {})
        fields, seen = {}, {c.lower() for c in COMMON}
        if o in existing:
            seen |= {f.lower() for f in have[o]}
        allow = set(ALLOW[o].split()) if o in ALLOW else None
        for f, p in props.items():
            if not re.fullmatch(r'[A-Z][A-Za-z0-9]*', f) or 'x-cloud' in p or f.lower() in seen:
                continue
            if f.endswith('ID') and f[:-2] + 'Id' in props:
                continue
            if allow is not None and f not in allow:
                continue
            if f in DENY_ON.get(o, ()) or (DENY.match(f) and not (o == 'Profile' and f == 'UserLicenseId')):
                continue
            if f.endswith('Address') and f[:-7] + 'Street' in props:
                continue
            if f + 'Id' in props:
                continue
            if o != 'User' and o != 'Organization' and f == 'Division':
                continue
            t = TYPES.get(f'{o}.{f}') or TYPES.get(f) or convert(o, f, p)
            if t is None:
                continue
            if re.fullmatch(r'(Hierarchy)?NumberOf\w+', f):
                t = 'INTEGER'
            if f in BASE_STRINGS and t not in ('STRING', 'PICKLIST', 'TEXTAREA', 'EMAIL', 'PHONE', 'MULTIPICKLIST'):
                t = 'STRING'
            r = None
            if f in LISTS:
                t = 'LIST'
            elif t == 'REFERENCE':
                r = refs(o, f, p)
                if not r:
                    continue
            fields[f] = [t, r]
            seen.add(f.lower())
        for f, (t, r) in parse(EXTRA.get(o, [])).items():
            fields[f] = [t, r or (refs(o, f, {}) if t == 'REFERENCE' else None)]
        if o in existing:
            result[o] = {'fields': fields}
        else:
            prefix = {'CaseTeamRole': '0B7'}.get(o) or objs.get(o, {}).get('keyPrefix') or inv.get(o) or '01J'
            result[o] = {'prefix': prefix, 'new': True, 'owner': 'OwnerId' in props, 'fields': fields}
    for o, (prefix, spec) in MANUAL.items():
        result[o] = {'prefix': prefix, 'new': True, 'owner': False, 'fields': parse(spec.split())}

    def has(o, f):
        return f in result.get(o, {}).get('fields', {}) or f in have.get(o, {})

    children = []
    for parent in sorted(known):
        for c in objs.get(parent, {}).get('childRelationships') or []:
            child, f, rel = c['childObject'], c['field'], c.get('relationshipName')
            if not rel or child not in result or parent not in result or f in COMMON or not has(child, f):
                continue
            spec = result[child]['fields'].get(f) or have.get(child, {}).get(f)
            if not spec or not spec[1] or parent not in spec[1].split(','):
                continue
            if parent in existing and child in existing and f in have[child]:
                continue
            children.append([parent, rel, child, f])
    for h, p in HISTORY.items():
        children.append([p, 'Histories', h, p + 'Id'])
    for o in NEW:
        if o.endswith('Share'):
            children.append([o[:-5], 'Shares', o, o[:-5] + 'Id'])
    children += [['EntityDefinition', 'Fields', 'FieldDefinition', 'EntityDefinitionId'],
                 ['PermissionSetGroup', 'PermissionSetGroupComponents', 'PermissionSetGroupComponent', 'PermissionSetGroupId'],
                 ['Group', 'QueueSobjects', 'QueueSobject', 'QueueId'],
                 ['EmailMessage', 'EmailMessageRelations', 'EmailMessageRelation', 'EmailMessageId']]
    uniq = {}
    for c in children:
        uniq.setdefault((c[0], c[1]), c)

    def sha(repo):
        return subprocess.check_output(['git', '-C', repo, 'rev-parse', 'HEAD'], text=True).strip()

    os.makedirs(DATA, exist_ok=True)
    with open(os.path.join(DATA, 'schema.json'), 'w') as out:
        out.write('{\n"sources": ' + json.dumps({'sf-explorer/sf-doc-to-json': sha(doc_repo), 'vladimyr/salesforce-key-prefixes': sha(prefix_repo)}) + ',\n"objects": {\n')
        out.write(',\n'.join(json.dumps(o) + ': ' + json.dumps(v) for o, v in result.items()))
        out.write('\n},\n"children": [\n' + ',\n'.join(json.dumps(c) for c in uniq.values()) + '\n]\n}\n')
    lic = open(os.path.join(doc_repo, 'LICENSE')).read() + '\n\n----\n\n' + open(os.path.join(prefix_repo, 'LICENSE')).read()
    open(os.path.join(DATA, 'LICENSE'), 'w').write(lic)


def existing_members():
    src = ''.join(open(os.path.join(RT, 'SObjects', n)).read() for n in ('StandardObjects.cs', 'SecurityObjects.cs'))
    # Hand-written partial classes elsewhere in the runtime also own members.
    for path in sorted(glob.glob(os.path.join(RT, '**', '*.cs'), recursive=True)):
        if os.path.dirname(path) == os.path.join(RT, 'SObjects'):
            continue
        text = open(path).read()
        for m in re.finditer(r'namespace Apex\.SObjects\s*[;{](.*?)(?=\nnamespace |\Z)', text, re.S):
            src += '\n' + m.group(1)
    out = {}
    parts = re.split(r'public (?:partial )?class (\w+)(?: : SObject)?', src)
    for i in range(1, len(parts), 2):
        out.setdefault(parts[i], set()).update(re.findall(r'(?:public|private)\s+(?:new\s+|static\s+)*[\w\.<>\?]+\s+(\w+)\s*(?:\{|=>|\(|;|=)', parts[i + 1]))
    return out


def accessor(f, t, name=None):
    name = name or f
    g = f'get("{f}")'
    s = f'set => put("{f}", value);'
    A = 'GeneratedFieldAccess.'
    table = {'BOOLEAN': ('bool?', f'{A}Flag({g}) ?? false'), 'INTEGER': ('int?', f'{A}Int({g})'), 'LONG': ('long?', f'{A}Long({g})'),
             'DOUBLE': ('decimal?', f'{A}Number({g})'), 'CURRENCY': ('decimal?', f'{A}Number({g})'), 'PERCENT': ('decimal?', f'{A}Number({g})'),
             'DATE': ('Date', f'{A}Day({g})'), 'DATETIME': ('Datetime', f'{A}Stamp({g})'), 'TIME': ('Time', f'{g} as Time'),
             'REFERENCE': ('ID', f'{A}Ref({g})'), 'ID': ('ID', f'{A}Ref({g})'), 'BASE64': ('Blob', f'{g} as Blob'),
             'ANYTYPE': ('object', g), 'LIST': ('Apex.System.List<string>', f'{A}Strings({g})')}
    clr, getter = table.get(t, ('string', f'{A}Text({g})'))
    return f'    public {clr} {name} {{ get => {getter}; {s} }}'


def generate():
    data = json.load(open(os.path.join(DATA, 'schema.json')))
    objects, children = data['objects'], data['children']
    def spec_fields(spec):
        fields = {}
        for item in spec.split():
            f, t = item.split(':')
            t, _, r = t.partition('>')
            fields[f] = [t, r or None]
        return fields

    for o, (prefix, owner, spec) in SUPPLEMENT.items():
        objects.setdefault(o, {'prefix': prefix, 'new': True, 'owner': owner, 'fields': spec_fields(spec)})
    for o, spec in SUPPLEMENT_FIELDS.items():
        target = objects.setdefault(o, {'fields': {}})['fields']
        for f, v in spec_fields(spec).items():
            target.setdefault(f, v)
    children = children + SUPPLEMENT_CHILDREN
    existing, appr, have = existing_schema()
    members = existing_members()
    for o, v in objects.items():
        if not v.get('new'):
            owned = {f.lower() for f in have[o]}
            v['fields'] = {f: spec for f, spec in v['fields'].items() if f.lower() not in owned}
    classes = set(members) | set(appr) | {o for o, v in objects.items() if v.get('new')}
    head = '// <auto-generated> by scripts/gen-standard-schema.py from third_party/salesforce-schema. </auto-generated>\n'

    def field(o, f, t, r):
        if t == 'LIST':
            t = 'STRING'
        if r:
            return f'Field("{o}", "{f}", DisplayType.{t}, "{f[:-2]}", "{r}")'
        line = f'Field("{o}", "{f}", DisplayType.{t})'
        if f'{o}.{f}' in PICKLISTS:
            line += ' with { PicklistValues = new[] { ' + ', '.join(f'"{v}"' for v in PICKLISTS[f'{o}.{f}']) + ' } }'
        return line

    reg = [head + 'namespace Apex.System;\n\npublic static partial class SchemaCatalog\n{\n    private static void RegisterGeneratedSchema()\n    {']
    for o, v in objects.items():
        fs = ',\n            '.join(field(o, f, t, r) for f, (t, r) in v['fields'].items())
        if v.get('new'):
            reg.append(f'        AddGenerated("{o}", "{v["prefix"]}", {"true" if v["owner"] else "false"}, () => new Apex.SObjects.{clr_name(o)}()' + (',\n            ' + fs if fs else '') + ');')
        elif fs:
            reg.append(f'        ExtendGenerated("{o}",\n            {fs});')
    for o in CHANGE_EVENTS:
        reg.append(f'        AddChangeEvent("{o}", () => new Apex.SObjects.{o}ChangeEvent());')
    for p, rel, c, f in children:
        reg.append(f'        LinkGenerated("{p}", "{rel}", "{c}", "{f}");')
    reg.append('    }\n}\n')
    open(os.path.join(RT, 'Schema', 'GeneratedSchema.cs'), 'w').write('\n'.join(reg))

    def body(o, fields, present, kids):
        lines, used = [], set(present) | BASE_MEMBERS | {o, 'SObjectType'}

        def add(name, line):
            if name in used:
                return
            used.add(name)
            lines.append(line)
        for f, (t, r) in fields.items():
            if '__' in f or f in COMMON or f in ('ReplayId', 'EventUuid'):
                continue
            add(f, accessor(f, t))
            for a in ALIASES.get(f'{o}.{f}', []):
                add(a, accessor(f, t, a))
        for f, (t, r) in fields.items():
            if not r or '__' in f or not f.endswith('Id') or f in COMMON:
                continue
            rel = f[:-2]
            target = r if ',' not in r and r in classes else 'SObject'
            clr = 'Apex.SObjects.' + clr_name(target) if target != 'SObject' else 'SObject'
            add(rel, f'    public {clr} {rel} {{ get => GeneratedFieldAccess.Parent<{clr}>(this, "{rel}"); set => AssignParent("{rel}", value); }}')
        for rel, c in kids:
            if c in classes:
                add(rel, f'    public Apex.System.List<Apex.SObjects.{c}> {rel} => StandardCustomFieldAccess.Children<Apex.SObjects.{c}>(this, "{rel}");')
        for pre in ('', 'Billing', 'Shipping', 'Mailing', 'Other', 'Additional', 'QuoteTo', 'PersonMailing', 'PersonOther'):
            if pre + 'Street' in fields and pre + 'City' in fields:
                add(pre + 'Address', f'    public Apex.System.Address {pre}Address => Apex.System.Address.FromRecord(this, "{pre}");')
        return lines

    kids = {}
    src = open(os.path.join(RT, 'Schema', 'SchemaCatalog.cs')).read()
    for o, fn in re.findall(r'RegisterStandard\("(\w+)", "\w+", \w+\(\), (\w+)\(\)\)', src):
        b = re.search(r'ChildRelationshipDef\[\] ' + fn + r'\(.*?\};', src, re.S).group(0)
        kids.setdefault(o, []).extend(re.findall(r'ChildRelationshipDef\("(\w+)", "(\w+)"', b))
    for p, rel, c, f in children:
        kids.setdefault(p, []).append((rel, c))

    out = [head + 'using Apex.System;\n\nnamespace Apex.SObjects;\n']

    def ctor(o, extra=()):
        return [f'public partial class {o} : SObject', '{', f'    public {o}() : base("{o}") {{ }}',
                f'    public static Apex.System.SObjectType SObjectType => SchemaCatalog.GetType("{o}");',
                '    public static Apex.System.SObjectType getSObjectType() => SObjectType;', *extra]
    for o, v in objects.items():
        if v.get('new'):
            head_lines = ctor(o)
            if o in CLR:
                head_lines = [l.replace(f'class {o} ', f'class {CLR[o]} ').replace(f'public {o}()', f'public {CLR[o]}()') for l in head_lines]
            out += head_lines + body(o, v['fields'], (), kids.get(o, [])) + ['}', '']
        else:
            merged = dict(have[o])
            merged.update(v['fields'])
            lines = body(o, merged, members.get(o, ()), kids.get(o, []))
            if lines:
                out += [f'public partial class {o}', '{'] + lines + ['}', '']
    for o in CHANGE_EVENTS:
        merged = dict(have.get(o, {}))
        merged.update(objects[o]['fields'])
        merged = {f: [t, r] for f, (t, r) in merged.items()}
        hdr = ['    public EventBus.ChangeEventHeader ChangeEventHeader { get => get("ChangeEventHeader") as EventBus.ChangeEventHeader; set => put("ChangeEventHeader", value); }']
        lines = [l for l in body(o, merged, (), []) if 'getSObject' not in l and 'Parent<' not in l and 'Address.FromRecord' not in l]
        out += ctor(o + 'ChangeEvent', hdr) + lines + ['}', '']
    open(os.path.join(RT, 'SObjects', 'GeneratedObjects.cs'), 'w').write('\n'.join(out))

    names = [clr_name(o) for o, v in objects.items() if v.get('new')] + [o + 'ChangeEvent' for o in CHANGE_EVENTS]
    open(os.path.join(ROOT, 'src', 'MoxygenSharp.Transpiler', 'GeneratedSchemaNames.cs'), 'w').write(
        head + 'namespace MoxygenSharp.Transpiler;\n\ninternal static class GeneratedSchemaNames\n{\n    public static readonly string[] All =\n    {\n'
        + '\n'.join(f'        "{n}",' for n in names) + '\n    };\n}\n')
    print(len(names), 'objects,', sum(len(v['fields']) for v in objects.values()), 'fields,', len(children), 'relationships')


if __name__ == '__main__':
    if len(sys.argv) > 1 and sys.argv[1] == 'extract':
        extract(sys.argv[2], sys.argv[3])
    generate()
