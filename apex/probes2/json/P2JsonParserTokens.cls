@IsTest
private class P2JsonParserTokens {
    @IsTest
    static void check() {
        JSONParser p = JSON.createParser('{"a":[1,2.5,"s",true,false,null]}');
        List<String> t = new List<String>();
        while (p.nextToken() != null) t.add(p.getCurrentToken().name());
        Assert.areEqual('START_OBJECT,FIELD_NAME,START_ARRAY,VALUE_NUMBER_INT,VALUE_NUMBER_FLOAT,VALUE_STRING,VALUE_TRUE,VALUE_FALSE,VALUE_NULL,END_ARRAY,END_OBJECT', String.join(t, ','), '\'START_OBJECT,FIELD_NAME,START_ARRAY,VALUE_NUMBER_INT,VALUE_NUMBER_FLOAT,VALUE_STRING,VALUE_TRUE,VALUE_FALSE,VALUE_NULL,END_ARRAY,END_OBJECT\' ;; String.join(t, \',\')');
    }
}
