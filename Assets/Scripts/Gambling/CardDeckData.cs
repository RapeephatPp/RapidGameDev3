using UnityEngine;

public enum CardSuit
{
    Spades = 0,
    Clubs = 1,
    Diamonds = 2,
    Hearts = 3
}

public enum CardRank
{
    Jack = 0,
    Queen = 1,
    King = 2,
    Ace = 3,
    Two = 4,
    Three = 5,
    Four = 6,
    Five = 7,
    Six = 8,
    Seven = 9,
    Eight = 10,
    Nine = 11,
    Ten = 12
}

[System.Serializable]
public readonly struct PlayingCard
{
    public readonly CardSuit Suit;
    public readonly CardRank Rank;

    public PlayingCard(CardSuit suit, CardRank rank)
    {
        Suit = suit;
        Rank = rank;
    }

    public int DeckIndex => ((int)Suit * 13) + (int)Rank;

    public int BaseBlackjackValue
    {
        get
        {
            switch (Rank)
            {
                case CardRank.Ace: return 11;
                case CardRank.Jack:
                case CardRank.Queen:
                case CardRank.King:
                case CardRank.Ten:
                    return 10;
                default:
                    // Two=4 -> 2, ..., Nine=11 -> 9
                    return (int)Rank - 2;
            }
        }
    }

    public string RankLabel
    {
        get
        {
            switch (Rank)
            {
                case CardRank.Jack: return "J";
                case CardRank.Queen: return "Q";
                case CardRank.King: return "K";
                case CardRank.Ace: return "A";
                default: return ((int)Rank - 2).ToString();
            }
        }
    }

    public string SuitSymbol
    {
        get
        {
            switch (Suit)
            {
                case CardSuit.Spades: return "♠";
                case CardSuit.Clubs: return "♣";
                case CardSuit.Diamonds: return "♦";
                case CardSuit.Hearts: return "♥";
                default: return "?";
            }
        }
    }

    public string DisplayLabel => RankLabel + SuitSymbol;
}

/// <summary>
/// Holds the 52 pixel-art card face sprites (ordered Spades -> Clubs -> Diamonds -> Hearts,
/// each J, Q, K, A, 2..10) plus 1 card-back sprite.
/// </summary>
[CreateAssetMenu(fileName = "SaloonCardDeck", menuName = "RapidGD3/Card Deck Data")]
public class CardDeckData : ScriptableObject
{
    public const int CardCount = 52;

    [Header("Card Sprites (Frame_0..Frame_51 = 52 Cards, Frame_52 = Back)")]
    [SerializeField] private Sprite[] cardSprites = new Sprite[CardCount];
    [SerializeField] private Sprite cardBackSprite;

    public Sprite CardBackSprite => cardBackSprite;

    public Sprite GetCardSprite(PlayingCard card)
    {
        int idx = card.DeckIndex;
        if (cardSprites == null || idx < 0 || idx >= cardSprites.Length)
        {
            return null;
        }
        return cardSprites[idx];
    }

#if UNITY_EDITOR
    public void SetDeckSpritesEditor(Sprite[] faces52, Sprite back)
    {
        cardSprites = new Sprite[CardCount];
        if (faces52 != null)
        {
            int len = Mathf.Min(CardCount, faces52.Length);
            for (int i = 0; i < len; i++)
            {
                cardSprites[i] = faces52[i];
            }
        }
        cardBackSprite = back;
        UnityEditor.EditorUtility.SetDirty(this);
    }
#endif
}
