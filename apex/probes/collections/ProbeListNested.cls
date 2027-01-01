@IsTest
private class ProbeListNested {
    @IsTest
    static void check() {
        List<List<Integer>> grid = new List<List<Integer>>{new List<Integer>{1, 2}, new List<Integer>{3}};
        Assert.areEqual(2, grid[0][1], 'areEqual(2, grid[0][1])');
    }
}
