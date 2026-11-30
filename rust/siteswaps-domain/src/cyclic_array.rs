use std::ops::Index;

/// An immutable array whose indexed access wraps at its length.
#[derive(Clone, Debug, PartialEq, Eq, Hash)]
pub struct CyclicArray<T> {
    items: Vec<T>,
}

impl<T> CyclicArray<T> {
    pub fn new(items: impl IntoIterator<Item = T>) -> Self {
        Self {
            items: items.into_iter().collect(),
        }
    }

    pub fn len(&self) -> usize {
        self.items.len()
    }

    pub fn is_empty(&self) -> bool {
        self.items.is_empty()
    }

    pub fn as_slice(&self) -> &[T] {
        &self.items
    }

    /// Gets an item at a cyclic non-negative index. Empty arrays return `None`.
    pub fn get(&self, index: usize) -> Option<&T> {
        if self.items.is_empty() {
            None
        } else {
            Some(&self.items[index % self.items.len()])
        }
    }

    pub fn get_signed(&self, index: isize) -> Option<&T> {
        usize::try_from(index)
            .ok()
            .and_then(|index| self.get(index))
    }

    pub fn iter(&self) -> CyclicArrayIter<'_, T> {
        CyclicArrayIter {
            array: self,
            position: 0,
        }
    }

    /// Repeats the underlying values `repetitions` times and yields their absolute positions.
    pub fn enumerate<R>(&self, repetitions: R) -> impl Iterator<Item = (usize, &T)>
    where
        R: TryInto<usize>,
    {
        let repetitions = repetitions.try_into().ok().unwrap_or(0);
        (0..repetitions).flat_map(move |repeat| {
            self.items
                .iter()
                .enumerate()
                .map(move |(position, value)| (repeat * self.items.len() + position, value))
        })
    }

    pub fn enumerate_values<R>(&self, repetitions: R) -> impl Iterator<Item = &T>
    where
        R: TryInto<usize>,
    {
        self.enumerate(repetitions).map(|(_, value)| value)
    }

    /// Rotates the complete array. This matches the source's infinite enumerator
    /// followed by `Skip(offset).Take(Length)`.
    pub fn rotate(&self, offset: isize) -> Self
    where
        T: Clone,
    {
        if self.items.is_empty() {
            return Self::new([]);
        }
        let length = self.len() as isize;
        let skip = ((offset % length) + length) % length;
        Self::new(
            self.items[skip as usize..]
                .iter()
                .chain(self.items[..skip as usize].iter())
                .cloned(),
        )
    }
}

impl<T> From<Vec<T>> for CyclicArray<T> {
    fn from(items: Vec<T>) -> Self {
        Self { items }
    }
}

impl<T, const N: usize> From<[T; N]> for CyclicArray<T> {
    fn from(items: [T; N]) -> Self {
        Self::new(items)
    }
}

impl<T> FromIterator<T> for CyclicArray<T> {
    fn from_iter<I: IntoIterator<Item = T>>(items: I) -> Self {
        Self::new(items)
    }
}

impl<T> Index<usize> for CyclicArray<T> {
    type Output = T;

    fn index(&self, index: usize) -> &Self::Output {
        &self.items[index % self.items.len()]
    }
}

impl<T> Index<isize> for CyclicArray<T> {
    type Output = T;

    fn index(&self, index: isize) -> &Self::Output {
        let index = usize::try_from(index).expect("cyclic array index must be non-negative");
        &self.items[index % self.items.len()]
    }
}

/// Infinite iterator, matching the source `CyclicArrayEnumerator` contract.
pub struct CyclicArrayIter<'a, T> {
    array: &'a CyclicArray<T>,
    position: usize,
}

impl<'a, T> Iterator for CyclicArrayIter<'a, T> {
    type Item = &'a T;

    fn next(&mut self) -> Option<Self::Item> {
        let value = &self.array[self.position];
        self.position += 1;
        Some(value)
    }
}

impl<'a, T> IntoIterator for &'a CyclicArray<T> {
    type Item = &'a T;
    type IntoIter = CyclicArrayIter<'a, T>;

    fn into_iter(self) -> Self::IntoIter {
        self.iter()
    }
}

#[cfg(test)]
mod tests {
    use super::CyclicArray;

    #[test]
    fn indexing_wraps_and_iteration_is_infinite() {
        let array = CyclicArray::from([0, 1, 2, 3, 4]);
        assert_eq!(array[0_usize], 0);
        assert_eq!(array[5_usize], 0);
        assert_eq!(array[6_usize], 1);
        assert!(std::panic::catch_unwind(|| array[-1_isize]).is_err());
        assert_eq!(
            array.iter().take(8).copied().collect::<Vec<_>>(),
            [0, 1, 2, 3, 4, 0, 1, 2]
        );
    }

    #[test]
    fn enumerate_returns_absolute_positions_and_values() {
        let array = CyclicArray::from([2, 4]);
        assert_eq!(
            array.enumerate(3).map(|(i, v)| (i, *v)).collect::<Vec<_>>(),
            [(0, 2), (1, 4), (2, 2), (3, 4), (4, 2), (5, 4)]
        );
        assert_eq!(
            array.enumerate_values(2).copied().collect::<Vec<_>>(),
            [2, 4, 2, 4]
        );
        assert_eq!(array.enumerate(0).count(), 0);
        assert_eq!(array.enumerate(-1).count(), 0);
    }

    #[test]
    fn rotate_wraps_the_complete_infinite_cycle() {
        let array = CyclicArray::from([0, 1, 2, 3, 4]);
        assert_eq!(array.rotate(0).as_slice(), [0, 1, 2, 3, 4]);
        assert_eq!(array.rotate(3).as_slice(), [3, 4, 0, 1, 2]);
        assert_eq!(array.rotate(-2).as_slice(), [3, 4, 0, 1, 2]);
        assert_eq!(array.rotate(5).as_slice(), [0, 1, 2, 3, 4]);
        assert_eq!(array.rotate(8).as_slice(), [3, 4, 0, 1, 2]);
    }

    #[test]
    fn empty_array_indexing_has_a_safe_get_path() {
        let array = CyclicArray::<i32>::new([]);
        assert!(array.get(0).is_none());
        assert!(array.get_signed(-1).is_none());
        assert_eq!(array.enumerate(4).count(), 0);
        assert_eq!(array.rotate(2).len(), 0);
    }
}
