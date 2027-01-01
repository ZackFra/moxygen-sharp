public class CB implements Cache.CacheBuilder { public Object doLoad(String k) { return 'built-' + k; } }
