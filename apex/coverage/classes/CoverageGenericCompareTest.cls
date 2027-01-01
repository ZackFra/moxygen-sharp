@IsTest
private class CoverageGenericCompareTest {
    public class Item {}

    @IsTest
    static void comparesGenericConstructions() {
        List<CoverageGenericCompareTest.Item> items = null;
        Assert.isFalse(items == new List<CoverageGenericCompareTest.Item>(), 'right operand');
        Assert.isTrue(new Map<String, List<Integer>>() != null, 'left operand');
        Boolean same = true ? items == new List<CoverageGenericCompareTest.Item>(new List<CoverageGenericCompareTest.Item>()) : true;
        Assert.isFalse(same, 'ternary operand');
        Assert.isTrue(new List<String>().size() == 0, 'member of construction');
    }
}
