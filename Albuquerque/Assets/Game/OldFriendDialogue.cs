using Shot = ABQ.OldFriendFilm.Shot;

namespace ABQ
{
    // Time on screen is independent of the accelerated day/night clock.
    internal static class OldFriendDialogue
    {
        internal readonly struct Line
        {
            internal readonly bool Jesse;
            internal readonly string Text;
            internal readonly float Duration;
            internal Line(bool jesse, string text, float duration)
                => (Jesse, Text, Duration) = (jesse, text, duration);
        }

        static Line Walt(string text, float duration) => new(false, text, duration);
        static Line Jess(string text, float duration) => new(true, text, duration);

        static readonly Line[] Bill =
        {
            Walt("Счёт пришёл раньше, чем зарплата.", 3.2f),
            Walt("Очень удобно. Для них.", 2.8f)
        };

        static readonly Line[] Call =
        {
            Jess("Мистер Уайт? Вы ещё помните меня?", 2.8f),
            Walt("Джесси, ты оставил мне три сообщения.", 3.1f),
            Jess("Мне нужна ваша помощь. Заплачу шестьсот.", 3.1f),
            Walt("Что именно тебе нужно?", 2.1f),
            Jess("Лучше поговорить лично.", 2.2f),
            Walt("Где?", 1.4f),
            Jess("На старой парковке у мойки A1A. Я на «Эль Камино».", 3.8f)
        };

        static readonly Line[] Meet =
        {
            Jess("Ну вот. Вы всё-таки приехали.", 2.6f),
            Walt("Ты сказал, что заплатишь.", 2.2f),
            Jess("Я сказал, что заплачу хорошо.", 2.6f),
            Walt("Шестьсот долларов — это не хорошо.", 2.9f),
            Jess("Для человека, который только что приехал, очень даже хорошо.", 4.1f),
            Walt("Ты хочешь, чтобы я это проверил?", 2.8f),
            Jess("Я хочу, чтобы вы сказали, почему покупатель вернул товар.", 4.0f),
            Walt("И ты не знаешь?", 1.9f),
            Jess("Если бы знал, вас бы здесь не было.", 3.0f),
            Jess("Кейс в кузове. Откиньте борт.", 2.4f)
        };

        static readonly Line[] Inspect =
        {
            Walt("Ты работал без контроля.", 2.3f),
            Jess("Я работал быстро.", 1.9f),
            Walt("Это не одно и то же.", 2.1f),
            Jess("На Менол проедьте заправку. Слева в пустыне стоит мой автодом.", 4.5f),
            Walt("Я исправлю эту ошибку один раз.", 2.9f),
            Jess("Конечно.", 1.6f),
            Walt("Я серьёзно.", 1.8f),
            Jess("Вот это и пугает.", 2.2f)
        };

        internal static readonly Line[] Road =
        {
            Jess("Вы всегда сами закрываете багажник?", 2.8f),
            Walt("Когда в нём шестьсот долларов, да.", 2.7f),
            Jess("Я думал, вы просто любите всё контролировать.", 3.4f),
            Walt("Это тоже.", 2.0f)
        };

        static readonly Line[] Deal =
        {
            Jess("Шестьсот. Как договаривались.", 2.8f),
            Walt("Если будет ещё работа, сначала звони мне.", 3.3f),
            Jess("Так это уже не «один раз»?", 2.5f),
            Walt("Я сказал — сначала звони.", 2.7f)
        };

        static readonly Line[] Home =
        {
            Walt("Этого мало, чтобы решить проблему.", 3.2f),
            Walt("Но достаточно, чтобы отложить её.", 3.4f)
        };

        internal static Line[] For(Shot shot) => shot switch
        {
            Shot.Bill => Bill, Shot.Call => Call, Shot.Meet => Meet, Shot.Inspect => Inspect,
            Shot.Deal => Deal, Shot.Home => Home,
            _ => throw new System.ArgumentOutOfRangeException(nameof(shot))
        };
    }
}
