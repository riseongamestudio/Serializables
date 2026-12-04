namespace RiseOn.Serializables.ProbeTypes {
    internal class OnlyViaSerType {
        public string Proof() { return "SerType-only-preserved-20261204"; }
    }
    internal class NotReferenced {
        public string Proof() { return "Must-be-stripped"; }
    }
    internal class OnlyViaPackageAsset {
        public string Proof() { return "Package-asset-preserved"; }
    }
    internal class OnlyViaPrefabOverride {
        public string Proof() { return "Prefab-override-preserved"; }
    }
    internal class OnlyViaSceneOverride {
        public string Proof() { return "Scene-override-preserved"; }
    }
    internal class OnlyViaLayeredOverride {
        public string Proof() { return "Layered-override-preserved"; }
    }
    internal class OnlyViaListOverride {
        public string Proof() { return "List-override-preserved"; }
    }
}