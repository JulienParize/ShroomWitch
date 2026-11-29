namespace ShroomWitch
{
    /// <summary>
    /// Ce que devient une couleur du dessin de la carte dans le terrain.
    /// </summary>
    public enum MapZoneKind
    {
        /// <summary>Sol simple (prairie, champ…) : seulement une couche de sol peinte.</summary>
        Ground,

        /// <summary>Forêt : remplie d'arbres. Une petite tache isolée de cette couleur = un seul grand arbre.</summary>
        Forest,

        /// <summary>Chemin : aucun arbre de forêt ne pousse dessus ni juste à côté.</summary>
        Path,

        /// <summary>Eau : le terrain est creusé et une surface d'eau est posée dessus.</summary>
        Water,

        /// <summary>Roche : une petite tache devient un tas de rochers, une grande reste un sol de roche (montagne).</summary>
        Rock,

        /// <summary>Point spécial (hutte, panneaux…) : le sol est mis à plat et un repère est posé.</summary>
        Landmark,
    }
}
