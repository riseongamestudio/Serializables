namespace RiseOn.Serializables.ProbeTypes {
    public class OnlyViaSerType {
        public string Proof() { return "SerType-only-preserved-20261204"; }
    }
    public class NotReferenced {
        public string Proof() { return "Must-be-stripped"; }
    }
    public class OnlyViaPackageAsset {
        public string Proof() { return "Package-asset-preserved"; }
    }
    public class OnlyViaPrefabOverride {
        public string Proof() { return "Prefab-override-preserved"; }
    }
    public class OnlyViaSceneOverride {
        public string Proof() { return "Scene-override-preserved"; }
    }
    public class OnlyViaLayeredOverride {
        public string Proof() { return "Layered-override-preserved"; }
    }
    public class OnlyViaListOverride {
        public string Proof() { return "List-override-preserved"; }
    }
}