using System.Collections.Generic;

namespace Carinderia
{
    /// <summary>Pantry helpers used by the "What will you cook?" picker (have / need per ingredient).</summary>
    public partial class GameManager
    {
        /// <summary>What one pot of this dish still needs (ingredient id -> amount short).</summary>
        public Dictionary<string, int> MissingForOnePot(RecipeDef r)
        {
            var miss = new Dictionary<string, int>();
            foreach (var kv in r.ingredients)
            {
                int shortBy = kv.Value - GetPantry(kv.Key);
                if (shortBy > 0) miss[kv.Key] = shortBy;
            }
            return miss;
        }
    }
}
