namespace LzsCover.App.Views;

using LzsCover.Core.Domain;
using LzsCover.Core.IO;

internal sealed record SignalFrame(ulong Mx, ulong My, ulong[] Upper, ulong[] Lower,
    ulong[] Xi, ulong[] Phi, ulong Bottom, ulong Right, int Column, int Row,
    string Caption, int[] Selected, bool Cv, bool Cn, int ScanX, int ScanY);

internal static class SignalModel
{
    internal static CoverageMatrix Example => MatrixTextParser.Parse("0101000\n1011010\n1110000\n1010111\n0100011").Matrix!;

    // One bit per column in each row. Xi propagates down, Phi to the right.
    internal static List<SignalFrame> Run(CoverageMatrix a, bool connected)
    {
        var frames = new List<SignalFrame>();
        ulong mx = a.FullMask, my = 0, bottom = 0, right = 0;
        var upper = new ulong[a.Rows];
        var lower = new ulong[a.Rows];
        var xi = new ulong[a.Rows];
        var phi = new ulong[a.Rows];
        var selected = new List<int>();
        int column = -1, row = -1, iteration = 0;
        void Save(string text, bool cv=false, bool cn=false, int scanX=-1, int scanY=-1) =>
            frames.Add(new(mx,my,[..upper],[..lower],[..xi],[..phi],bottom,right,column,row,
                iteration == 0 ? text : $"Итерация {iteration}  ·  {text}",[..selected],cv,cn,scanX,scanY));
        var empty = a.FindEmptyColumns();
        if (empty.Count > 0)
        {
            Save("Покрытие невозможно. Пустые столбцы — " + string.Join(", ",empty.Select(c=>c+1)));
            return frames;
        }
        Save("Начало. Все столбцы активны, триггеры в состоянии A.");
        while (mx != 0)
        {
            iteration++;
            column = row = -1;
            my = bottom = right = 0;
            Array.Clear(upper); Array.Clear(lower); Array.Clear(xi); Array.Clear(phi);
            Save("Сброс триггеров. Поиск столбца с минимальным количеством единиц.");
            for (int tick=1;;tick++)
            {
                ulong seen = 0;
                for (int r=0;r<a.Rows;r++)
                {
                    seen |= mx & a.RowMask(r) & ~upper[r];
                    xi[r] = seen;
                }
                Save($"Св · такт {tick}. Сигналы установились сверху вниз.");
                // A cell switches when its incoming signal is low, including the first one.
                for (int r=0;r<a.Rows;r++)
                    upper[r] |= mx & ~(r==0 ? 0UL : xi[r-1]);
                bottom = mx & ~seen;
                Save($"Импульс Св {tick}. Нули до первой оставшейся единицы и сама единица переходят в B." +
                    (bottom!=0 ? " Достигнуто нижнее обрамление." : ""),cv:true);
                if (bottom!=0) break;
            }
            for (int i=0;;i++)
            {
                bool hit=(bottom & (1UL<<i))!=0;
                Save($"Нижнее обрамление · T₀ → элемент {i+1}. {(hit?"B — сигнал выбора.":"A — передача дальше.")}",scanX:i);
                if(hit) { column=i; break; }
            }
            for (int r=0;r<a.Rows;r++) if(a[r,column]) my |= 1UL<<r;
            Save($"Нижнее обрамление. Первый слева — столбец {column+1}. MY выделяет кандидатов. Поиск строки с максимальным количеством единиц.");
            ulong enabled = connected ? mx : a.FullMask;
            for (int tick=1;;tick++)
            {
                ulong completed=0;
                for(int r=0;r<a.Rows;r++)
                {
                    if ((my & (1UL<<r))==0) continue;
                    ulong zeros = enabled & ~a.RowMask(r) & ~lower[r];
                    // The first remaining zero raises φ for the rest of this row.
                    phi[r] = zeros==0 ? 0 : (ulong.MaxValue << System.Numerics.BitOperations.TrailingZeroCount(zeros)) & a.FullMask;
                    if(zeros==0) completed |= 1UL<<r;
                }
                Save($"Сн · такт {tick}. Сигналы установились слева направо.");
                for(int r=0;r<a.Rows;r++)
                    if ((my & (1UL<<r))!=0) lower[r] |= enabled & ~(phi[r]<<1);
                right=completed;
                Save($"Импульс Сн {tick}. Единицы до первого оставшегося нуля и сам ноль переходят в B." +
                    (right!=0 ? " Достигнуто правое обрамление." : ""),cn:true);
                if(right!=0) break;
            }
            for (int i=0;;i++)
            {
                bool hit=(right & (1UL<<i))!=0;
                Save($"Правое обрамление · S₀ ↓ элемент {i+1}. {(hit?"B — сигнал выбора.":"A — передача дальше.")}",scanY:i);
                if(hit) { row=i; break; }
            }
            selected.Add(row);
            Save($"Правое обрамление. Первая сверху — строка {row+1}. Запись импликанты.");
            mx &= ~a.RowMask(row);
            Save(mx==0 ? "Все столбцы покрыты. MX = 0." : $"Выбрана строка {row+1}. Маска MX обновлена.");
        }
        return frames;
    }
}
