namespace DACS_Nhom19.Services.Scheduling
{
    public static class ShiftTimeCalculator
    {
        /// <summary>
        /// Chuyển ngày làm và giờ ca thành khoảng DateTime đầy đủ.
        ///
        /// Ví dụ:
        /// Ngày làm: 20/11
        /// Bắt đầu: 20:00
        /// Kết thúc: 02:00
        ///
        /// Kết quả:
        /// 20/11 20:00 -> 21/11 02:00
        ///
        /// Không chấp nhận hai giờ bằng nhau vì không phân biệt được
        /// ca 0 giờ và ca 24 giờ.
        /// </summary>
        public static ShiftInterval CreateInterval(
            DateOnly workDate,
            TimeOnly startTime,
            TimeOnly endTime)
        {
            if (startTime == endTime)
            {
                throw new ArgumentException(
                    "Giờ bắt đầu và giờ kết thúc không được bằng nhau.");
            }

            DateTime start = workDate.ToDateTime(startTime);
            DateTime end = workDate.ToDateTime(endTime);

            if (endTime < startTime)
            {
                end = end.AddDays(1);
            }

            return new ShiftInterval(start, end);
        }

        /// <summary>
        /// Dùng khoảng nửa mở [Start, End):
        /// 08:00-12:00 và 12:00-16:00 không chồng giờ.
        /// Khoảng nghỉ tối thiểu được kiểm tra riêng.
        /// </summary>
        public static bool Overlaps(
            DateTime firstStart,
            DateTime firstEnd,
            DateTime secondStart,
            DateTime secondEnd)
        {
            return firstStart < secondEnd
                && secondStart < firstEnd;
        }

        /// <summary>
        /// Số giờ thuộc phần giao giữa ca làm và một khoảng thời gian.
        /// Dùng để chia giờ của ca qua đêm vào đúng ngày/tuần.
        /// </summary>
        public static decimal HoursInside(
            DateTime shiftStart,
            DateTime shiftEnd,
            DateTime rangeStart,
            DateTime rangeEnd)
        {
            DateTime start = shiftStart > rangeStart
                ? shiftStart
                : rangeStart;

            DateTime end = shiftEnd < rangeEnd
                ? shiftEnd
                : rangeEnd;

            if (end <= start)
            {
                return 0;
            }

            return (decimal)(end - start).TotalMinutes / 60m;
        }

        public static DateTime StartOfWeek(DateTime date)
        {
            int daysSinceMonday = ((int)date.DayOfWeek + 6) % 7;

            return date.Date.AddDays(-daysSinceMonday);
        }
    }
}