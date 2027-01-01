@IsTest
private class P2JsonTree {
    @IsTest
    static void check() {
        Node n = (Node) JSON.deserialize('{"v":1,"kids":[{"v":2,"kids":[{"v":3}]}]}', Node.class);
        Assert.areEqual(3, n.kids[0].kids[0].v, '3 ;; n.kids[0].kids[0].v');
    }

    class Node { Integer v; List<Node> kids; }
}
